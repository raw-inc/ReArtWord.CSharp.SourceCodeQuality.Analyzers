using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.Formatting;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Configuration;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;

/// <summary>
/// 三項演算子をソース順にたどり、対応する疑問符とコロンの表示桁を揃えます。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(TernaryLayoutCodeFixProvider)), Shared]
public sealed class TernaryLayoutCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW456"];

    /// <inheritdoc />
    public override FixAllProvider GetFixAllProvider() => FixAllProvider.Create(
        static (context, document, diagnostics) => FixAsync(document, diagnostics, context.CancellationToken));

    /// <inheritdoc />
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        Document? updated = await FixAsync(context.Document, context.Diagnostics, context.CancellationToken).ConfigureAwait(false);
        if (updated is not null)
        {
            context.RegisterCodeFix(
                CodeAction.Create("三項演算子の表示桁を揃える", _ => Task.FromResult(updated), "RAW456.TernaryLayout"),
                context.Diagnostics);
        }
    }

    /// <summary>
    /// 入れ子の診断から同じ最外式に戻り、移動後の桁を使って全体を整えます。
    /// </summary>
    private static async Task<Document?> FixAsync(
        Document document,
        ImmutableArray<Diagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        SyntaxNode? root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        CallerArgumentExpressionGuard? caller = await CallerArgumentExpressionGuard.CreateAsync(document, cancellationToken).ConfigureAwait(false);
        if (root is null || caller is null)
        {
            return null;
        }

        HashSet<ConditionalExpressionSyntax> groups = [];
        foreach (Diagnostic item in diagnostics)
        {
            SyntaxToken token = root.FindToken(item.Location.SourceSpan.Start);
            if (item.Location.SourceTree == root.SyntaxTree && token.Parent is ConditionalExpressionSyntax expression
                && !caller.IsCaptured(root, token.Span))
            {
                groups.Add(expression.AncestorsAndSelf().OfType<ConditionalExpressionSyntax>().Last());
            }
        }

        SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        string newline = text.Lines.Count > 1
            ? text.ToString(TextSpan.FromBounds(text.Lines[0].End, text.Lines[1].Start))
            : (await document.GetOptionsAsync(cancellationToken).ConfigureAwait(false)).GetOption(FormattingOptions.NewLine);
        decimal fullWidth = AnalyzerConfigurationReader.GetFullWidthCharacterWidth(document.Project.AnalyzerOptions, cancellationToken);
        List<TextChange> changes = [];
        StringBuilder line = new();
        int position = 0;
        foreach (ConditionalExpressionSyntax group in groups.OrderBy(static n => n.SpanStart))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!CanFormat(group))
            {
                continue;
            }

            Dictionary<ConditionalExpressionSyntax, int> columns = [];
            foreach (SyntaxToken token in group.DescendantTokens())
            {
                if (token.Parent is not ConditionalExpressionSyntax ternary
                    || (token != ternary.QuestionToken && token != ternary.ColonToken)
                    || caller.IsCaptured(root, token.Span))
                {
                    continue;
                }

                int end = token.GetPreviousToken().Span.End;
                int start = token.GetNextToken().SpanStart;
                AppendThrough(end);
                if (token == ternary.QuestionToken)
                {
                    Replace(token.SpanStart, " ");
                    SourceText prefix = SourceText.From(line.ToString());
                    decimal column = TernaryDisplay.GetDisplayColumn(prefix, new LinePosition(0, prefix.Length), fullWidth);
                    if (column > 65536)
                    {
                        // 極端な幅の指定で巨大な空白文字列を生成しないようにします。
                        return null;
                    }

                    columns[ternary] = (int)column;
                }
                else
                {
                    Replace(token.SpanStart, newline + new string(' ', columns[ternary]));
                }

                AppendThrough(token.Span.End);
                Replace(start, " ");
            }
        }

        if (changes.Count == 0)
        {
            return null;
        }

        Document updated = document.WithText(text.WithChanges(changes));
        SyntaxNode? result = await updated.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        // 同じ行に並ぶ複数の式を改行すると AreEquivalent が false になる場合があります。
        // 字句と各ノードの子の数を構文順に照合し、空白以外の変更を除きます。
        if (result is null || !Shape(root).SequenceEqual(Shape(result)))
        {
            return null;
        }

        return await TernaryColumnAlignment.PreserveAsync(document, updated, cancellationToken).ConfigureAwait(false);

        static IEnumerable<(int Kind, int Children, bool Missing, string? Text)> Shape(SyntaxNode node) =>
            node.DescendantNodesAndTokens().Select(static item =>
                (item.RawKind, item.ChildNodesAndTokens().Count, item.IsMissing, item.IsToken ? item.AsToken().Text : null));

        void AppendThrough(int end)
        {
            int start = text.Lines.GetLineFromPosition(end).Start;
            if (start > position)
            {
                line.Clear();
                position = start;
            }

            line.Append(text.ToString(TextSpan.FromBounds(position, end)));
            position = end;
        }

        void Replace(int end, string replacement)
        {
            TextSpan span = TextSpan.FromBounds(position, end);
            if (text.ToString(span) != replacement)
            {
                changes.Add(new TextChange(span, replacement));
            }

            int lastBreak = replacement.LastIndexOf('\n');
            if (lastBreak >= 0)
            {
                line.Clear();
            }

            line.Append(replacement, lastBreak + 1, replacement.Length - lastBreak - 1);
            position = end;
        }
    }

    /// <summary>
    /// 改行できない補間式や、記号の前後にコメント・指示行があるまとまりを除きます。
    /// </summary>
    private static bool CanFormat(ConditionalExpressionSyntax group)
    {
        if (group.ContainsDiagnostics || group.ContainsDirectives)
        {
            return false;
        }

        foreach (ConditionalExpressionSyntax expression in group.DescendantNodesAndSelf().OfType<ConditionalExpressionSyntax>())
        {
            if (!InterpolationLayout.CanInsertLineBreak(expression))
            {
                return false;
            }

            if (!HasOnlySpaces(expression.QuestionToken) || !HasOnlySpaces(expression.ColonToken))
            {
                return false;
            }
        }

        return true;

        static bool HasOnlySpaces(SyntaxToken token) =>
            token.GetPreviousToken().TrailingTrivia.Concat(token.LeadingTrivia)
                .Concat(token.TrailingTrivia).Concat(token.GetNextToken().LeadingTrivia)
                .All(static t => t.IsKind(SyntaxKind.WhitespaceTrivia) || t.IsKind(SyntaxKind.EndOfLineTrivia));
    }
}
