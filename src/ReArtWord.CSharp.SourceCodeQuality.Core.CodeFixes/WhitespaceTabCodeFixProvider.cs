using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.Formatting;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;

/// <summary>
/// 空白として使われたタブを、文書のタブ幅に合わせて置き換えます。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(WhitespaceTabCodeFixProvider)), Shared]
public sealed class WhitespaceTabCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW454"];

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
                CodeAction.Create("空白のタブをスペースに置き換える", _ => Task.FromResult(updated), "RAW454.WhitespaceTab"),
                context.Diagnostics);
        }
    }

    /// <summary>
    /// タブが複数あっても、同じ空白区間を1回だけ変換します。
    /// </summary>
    private static async Task<Document?> FixAsync(
        Document document,
        ImmutableArray<Diagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        SyntaxNode? root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        SemanticModel? model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || model is null)
        {
            return null;
        }

        CallerArgumentExpressionGuard caller = new(model, cancellationToken);
        int width = await GetTabWidthAsync(document, root.SyntaxTree, cancellationToken).ConfigureAwait(false);
        SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<TextSpan, TextChange> changes = [];
        foreach (Diagnostic diagnostic in diagnostics)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SyntaxTrivia trivia = root.FindTrivia(diagnostic.Location.SourceSpan.Start);
            if (diagnostic.Location.SourceTree != root.SyntaxTree || !trivia.IsKind(SyntaxKind.WhitespaceTrivia)
                || changes.ContainsKey(trivia.Span) || caller.IsCaptured(root, trivia.Span))
            {
                continue;
            }

            SyntaxToken brace = trivia.Token.IsKind(SyntaxKind.CloseParenToken) ? trivia.Token.GetNextToken() : trivia.Token;
            if (BraceCodeFixProvider.TryGetJoinGap(brace, text, model.Compilation, out TextSpan gap) && gap.Contains(trivia.Span))
            {
                changes[gap] = new TextChange(gap, string.Empty);
                continue;
            }

            TextLine line = text.Lines.GetLineFromPosition(trivia.SpanStart);
            if (root.DescendantTokens(line.Span).Any(t => t.SpanStart >= trivia.Span.End
                && t.Parent is ConditionalExpressionSyntax && t.Kind() is SyntaxKind.QuestionToken or SyntaxKind.ColonToken))
            {
                // 三項演算子の表示桁は式全体で合わせる必要があります。
                continue;
            }

            string whitespace = trivia.ToString();
            if (whitespace.Any(static c => c is not (' ' or '\t')))
            {
                continue;
            }

            string replacement;
            if (line.Start == trivia.SpanStart)
            {
                int column = 0;
                foreach (char c in whitespace)
                {
                    column += c == '\t' ? width - (column % width) : 1;
                }

                replacement = new string(' ', column);
            }
            else
            {
                SyntaxToken right = root.FindToken(trivia.SpanStart - 1).GetNextToken();
                replacement = right.SpanStart == trivia.Span.End && right.IsKind(SyntaxKind.CommaToken)
                    ? string.Empty : " ";
            }

            changes[trivia.Span] = new TextChange(trivia.Span, replacement);
        }

        return changes.Count == 0 ? null
            : await TernaryColumnAlignment.PreserveAsync(document, document.WithText(text.WithChanges(changes.Values)), cancellationToken)
                .ConfigureAwait(false);
    }

    /// <summary>
    /// ファイルの設定を優先し、数値の指定がなければホストのタブ幅を使います。
    /// </summary>
    private static async Task<int> GetTabWidthAsync(Document document, SyntaxTree tree, CancellationToken cancellationToken)
    {
        var options = document.Project.AnalyzerOptions.AnalyzerConfigOptionsProvider.GetOptions(tree);
        if (TryRead("tab_width", out int width) || TryRead("indent_size", out width))
        {
            return width;
        }

        var host = await document.GetOptionsAsync(cancellationToken).ConfigureAwait(false);
        int size = host.GetOption(FormattingOptions.TabSize);
        return size is > 0 and <= 256 ? size : 4;

        bool TryRead(string key, out int value)
        {
            value = 0;
            return options.TryGetValue(key, out string? setting)
                && int.TryParse(setting, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out value)
                && value is > 0 and <= 256;
        }
    }
}
