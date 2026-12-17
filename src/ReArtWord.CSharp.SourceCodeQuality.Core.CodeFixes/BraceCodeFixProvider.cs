using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;

/// <summary>
/// 制御文の本体をブロックで囲み、開き波括弧の位置を整えます。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(BraceCodeFixProvider)), Shared]
public sealed class BraceCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW441", "RAW442", "RAW452"];

    /// <inheritdoc />
    public override FixAllProvider GetFixAllProvider() => FixAllProvider.Create(
        static (context, document, diagnostics) => FixAsync(document, diagnostics, context.CancellationToken));

    /// <inheritdoc />
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        Document? updated = await FixAsync(context.Document, context.Diagnostics, context.CancellationToken).ConfigureAwait(false);
        if (updated is not null)
        {
            Diagnostic diagnostic = context.Diagnostics[0];
            string title = diagnostic.Id switch
            {
                "RAW452" when diagnostic.Properties.ContainsKey(MethodBraceLayout.JoinProperty) => "開き波括弧を閉じ丸括弧の直後に置く",
                "RAW452" => "開き波括弧を次の行に置く",
                _ => "波括弧を補い、開き波括弧を改行する",
            };
            context.RegisterCodeFix(
                CodeAction.Create(title, _ => Task.FromResult(updated), "RAW441.Brace"),
                context.Diagnostics);
        }
    }

    /// <summary>
    /// タブや連続スペースの修正では、RAW452 が有効な箇所だけ仮引数リストと本体を連結します。
    /// </summary>
    internal static bool TryGetJoinGap(SyntaxToken brace, SourceText text, Compilation compilation, out TextSpan gap)
    {
        if (MethodBraceLayout.GetPlacement(brace, text, out gap) != BracePlacement.Join)
        {
            return false;
        }

        return IsPlacementEnabled(Location.Create(brace.SyntaxTree!, gap), compilation);
    }

    /// <summary>
    /// 仮引数の折り返しを直した後の配置に合わせ、同じ宣言の開き波括弧だけを調整します。
    /// </summary>
    internal static TextChange? GetMethodBraceChange(MethodDeclarationSyntax method, bool wrapped, SourceText text, Compilation compilation)
    {
        SyntaxToken brace = method.Body?.OpenBraceToken ?? default;
        BracePlacement placement = MethodBraceLayout.GetPlacement(brace, text, out TextSpan gap, wrapped);
        if (placement == BracePlacement.Join && IsPlacementEnabled(Location.Create(method.SyntaxTree, gap), compilation))
        {
            return new TextChange(gap, string.Empty);
        }

        if (placement == BracePlacement.NewLine && IsPlacementEnabled(brace.GetLocation(), compilation))
        {
            return new TextChange(LeadingSpace(text, brace.SpanStart), FirstLineBreak(text) + LineIndent(text, method));
        }

        return null;
    }

    /// <summary>
    /// 修正前の位置で、ファイル別設定と pragma による抑制を確認します。
    /// </summary>
    private static bool IsPlacementEnabled(Location location, Compilation compilation)
    {
        Diagnostic diagnostic = Diagnostic.Create("RAW452", "可読性", string.Empty, DiagnosticSeverity.Error,
            DiagnosticSeverity.Error, isEnabledByDefault: true, warningLevel: 0, location: location);
        return CompilationWithAnalyzers.GetEffectiveDiagnostics(ImmutableArray.Create(diagnostic), compilation)
            .Any(static item => !item.IsSuppressed);
    }

    /// <summary>
    /// 診断を本体と既存の開き波括弧に対応付けます。else if は分割しません。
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

        HashSet<StatementSyntax> bodies = [];
        HashSet<SyntaxToken> braces = [];
        SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<TextSpan, TextChange> changes = [];
        foreach (Diagnostic diagnostic in diagnostics)
        {
            TextSpan span = diagnostic.Location.SourceSpan;
            if (diagnostic.Location.SourceTree != root.SyntaxTree
                || caller.IsCaptured(root, new TextSpan(span.Start, 0)))
            {
                continue;
            }

            if (diagnostic.Id == "RAW452" && diagnostic.Properties.ContainsKey(MethodBraceLayout.JoinProperty))
            {
                SyntaxToken brace = root.FindToken(span.End);
                if (MethodBraceLayout.GetPlacement(brace, text, out TextSpan gap) == BracePlacement.Join && gap == span)
                {
                    changes[gap] = new TextChange(gap, string.Empty);
                }

                continue;
            }

            SyntaxToken token = root.FindToken(span.Start);
            if (token.Parent is null || !InterpolationLayout.CanInsertLineBreak(token.Parent))
            {
                continue;
            }

            if (diagnostic.Id == "RAW452")
            {
                if (token.IsKind(SyntaxKind.OpenBraceToken) && token.Span == span)
                {
                    braces.Add(token);
                }
            }
            else if (token.Parent.FirstAncestorOrSelf<StatementSyntax>() is { } body
                && body.SpanStart == token.SpanStart && CanWrap(body))
            {
                bodies.Add(body);
            }
        }

        if (braces.Count + bodies.Count + changes.Count == 0)
        {
            return null;
        }

        var options = await document.GetOptionsAsync(cancellationToken).ConfigureAwait(false);
        int width = options.GetOption(FormattingOptions.IndentationSize);
        string unit = options.GetOption(FormattingOptions.UseTabs) ? "\t" : new string(' ', width is > 0 and <= 256 ? width : 4);
        string newline = text.Lines.Count > 1 ? FirstLineBreak(text) : options.GetOption(FormattingOptions.NewLine);
        foreach (SyntaxToken brace in braces)
        {
            SyntaxNode? header = brace.Parent is BlockSyntax or AccessorListSyntax ? brace.Parent.Parent : brace.Parent;
            TextSpan gap = LeadingSpace(text, brace.SpanStart);
            changes[gap] = new TextChange(gap, newline + Indent(header!));
        }

        // 外側から処理し、同じ位置で閉じる内側の波括弧は既存の改行の前に差し込みます。
        foreach (StatementSyntax body in bodies.OrderBy(static s => s.SpanStart))
        {
            cancellationToken.ThrowIfCancellationRequested();
            string indent = Indent(body.Parent!);
            TextSpan before = LeadingSpace(text, body.SpanStart);
            string start = before.Start == text.Lines.GetLineFromPosition(body.SpanStart).Start ? string.Empty : newline;
            changes[before] = new TextChange(before, start + indent + "{" + newline + indent + unit);

            int end = body.Span.End;
            foreach (SyntaxTrivia trivia in body.GetTrailingTrivia())
            {
                if (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))
                {
                    end = trivia.Span.End;
                }
            }

            SyntaxToken next = body.GetLastToken().GetNextToken();
            bool beforeElse = next.IsKind(SyntaxKind.ElseKeyword)
                && text.Lines.GetLineFromPosition(end).Span.Contains(next.Span);
            TextSpan after = TextSpan.FromBounds(end, beforeElse ? next.SpanStart : end);
            string close = newline + indent + "}";
            if (changes.TryGetValue(after, out TextChange outer))
            {
                close += outer.NewText;
            }
            else if (beforeElse)
            {
                close += newline + Indent(next.Parent!);
            }

            changes[after] = new TextChange(after, close);
        }

        Document updated = document.WithText(text.WithChanges(changes.Values));
        SyntaxNode? result = await updated.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        SyntaxNode expected = root.ReplaceNodes(bodies, static (_, rewritten) => SyntaxFactory.Block(rewritten));
        // 構文の種類とトークン列の両方を比較し、else の所属などが変わる編集を除きます。
        return result is not null && Shape(expected).SequenceEqual(Shape(result))
            ? await TernaryColumnAlignment.PreserveAsync(document, updated, cancellationToken).ConfigureAwait(false)
            : null;

        static IEnumerable<(int Kind, string? Text)> Shape(SyntaxNode node) =>
            node.DescendantNodesAndTokens().Select(static item => (item.RawKind, item.IsToken ? item.AsToken().Text : null));

        string Indent(SyntaxNode header)
        {
            if (header is ElseClauseSyntax { Parent: IfStatementSyntax owner })
            {
                header = owner;
            }

            while (header is IfStatementSyntax { Parent: ElseClauseSyntax { Parent: IfStatementSyntax first } })
            {
                header = first;
            }

            if (header is StatementSyntax statement && bodies.Contains(statement))
            {
                return Indent(statement.Parent!) + unit;
            }

            return LineIndent(text, header);
        }
    }

    /// <summary>
    /// 文書の先頭の改行コードを使います。
    /// </summary>
    private static string FirstLineBreak(SourceText text)
    {
        TextLine line = text.Lines[0];
        return text.ToString(TextSpan.FromBounds(line.End, line.EndIncludingLineBreak));
    }

    /// <summary>
    /// 宣言や制御文の先頭行と同じ字下げを取得します。
    /// </summary>
    private static string LineIndent(SourceText text, SyntaxNode header)
    {
        string content = text.Lines.GetLineFromPosition(header.SpanStart).ToString();
        return content.Substring(0, content.Length - content.TrimStart().Length);
    }

    /// <summary>
    /// 宣言の有効範囲や指示行の対応を変えるおそれがある本体には手を加えません。
    /// </summary>
    private static bool CanWrap(StatementSyntax body)
    {
        if (body is BlockSyntax || body.ContainsDiagnostics || body.Parent is not { } parent || parent.ContainsDirectives
            || body.DescendantNodesAndSelf().Any(static n => n is LabeledStatementSyntax or DeclarationExpressionSyntax
                or SingleVariableDesignationSyntax or LocalDeclarationStatementSyntax))
        {
            return false;
        }

        return parent switch
        {
            IfStatementSyntax condition => condition.Statement == body,
            ElseClauseSyntax clause => clause.Statement == body && body is not IfStatementSyntax,
            ForStatementSyntax loop => loop.Statement == body,
            ForEachStatementSyntax loop => loop.Statement == body,
            WhileStatementSyntax loop => loop.Statement == body,
            _ => false,
        };
    }

    /// <summary>
    /// 同じ行の直前の空白だけを置換し、コメントと既存の改行を残します。
    /// </summary>
    private static TextSpan LeadingSpace(SourceText text, int position)
    {
        int start = position;
        while (start > 0 && text[start - 1] is ' ' or '\t')
        {
            start--;
        }

        return TextSpan.FromBounds(start, position);
    }
}
