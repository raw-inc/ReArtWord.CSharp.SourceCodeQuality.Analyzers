using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;

/// <summary>
/// コメント・メンバー・属性・実行ブロック・文の空行を境界ごとに整えます。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(BlankLineCodeFixProvider)), Shared]
public sealed class BlankLineCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW401", "RAW402", "RAW430", "RAW431", "RAW432"];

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
                CodeAction.Create("空行の数を整える", _ => Task.FromResult(updated), "RAW401.BlankLine"),
                context.Diagnostics);
        }
    }

    /// <summary>
    /// 診断位置が異なる場合も、同じ連続空行を一つの範囲にまとめます。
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

        SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        var options = document.Project.CompilationOptions?.SyntaxTreeOptionsProvider;
        Dictionary<TextSpan, TextChange> changes = [];
        foreach (Diagnostic diagnostic in diagnostics)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (diagnostic.Location.SourceTree != root.SyntaxTree || caller.IsCaptured(root, diagnostic.Location.SourceSpan))
            {
                continue;
            }

            int position = diagnostic.Location.SourceSpan.Start;
            TextLine line = text.Lines.GetLineFromPosition(position);
            if (position != line.Start)
            {
                TextChange? change = diagnostic.Id switch
                {
                    "RAW430" => SplitMembers(root, text, position),
                    "RAW432" => SplitStatements(root, text, position),
                    _ => null,
                };
                if (change is { } split)
                {
                    changes[split.Span] = split;
                }

                continue;
            }

            int first = line.LineNumber;
            int next = first;
            while (first > 0 && IsBlank(text.Lines[first - 1]))
            {
                first--;
            }

            while (next < text.Lines.Count && IsBlank(text.Lines[next]))
            {
                next++;
            }

            if (first == 0 || next == text.Lines.Count || !IsEditable(root, text, first, next))
            {
                continue;
            }

            TextLine before = text.Lines[first - 1];
            TextLine after = text.Lines[next];
            int anchor = after.End - after.ToString().TrimStart().Length;
            SyntaxTrivia trivia = root.FindTrivia(anchor);
            bool comment = trivia.Kind() is SyntaxKind.SingleLineCommentTrivia or SyntaxKind.MultiLineCommentTrivia
                or SyntaxKind.SingleLineDocumentationCommentTrivia or SyntaxKind.MultiLineDocumentationCommentTrivia;
            bool attribute = IsAttributeGap(root, after.Start) && Enabled("RAW430");
            if (comment && attribute && Enabled("RAW401"))
            {
                // 属性と宣言の間は空行禁止ですが、コメントの前には1行必要です。
                continue;
            }

            SyntaxToken previous = PreviousToken(root, after.Start);
            bool noBlank = attribute || diagnostic.Id == "RAW402"
                || (comment && Enabled("RAW402") && previous.IsKind(SyntaxKind.OpenBraceToken) && before.Span.Contains(previous.Span));
            TextSpan gap = TextSpan.FromBounds(text.Lines[first].Start, after.Start);
            if (noBlank || first == next || next - first > 1)
            {
                string replacement = noBlank ? string.Empty : first == next
                    ? text.ToString(TextSpan.FromBounds(before.End, before.EndIncludingLineBreak))
                    : text.ToString(text.Lines[first].SpanIncludingLineBreak);
                if (text.ToString(gap) != replacement)
                {
                    changes[gap] = new TextChange(gap, replacement);
                }
            }
        }

        return changes.Count == 0 ? null
            : await TernaryColumnAlignment.PreserveAsync(document, document.WithText(text.WithChanges(changes.Values)), cancellationToken)
                .ConfigureAwait(false);

        bool Enabled(string id) =>
            options is null || (!options.TryGetDiagnosticValue(root.SyntaxTree, id, cancellationToken, out ReportDiagnostic value)
                && !options.TryGetGlobalDiagnosticValue(id, cancellationToken, out value))
                || value != ReportDiagnostic.Suppress;
    }

    /// <summary>
    /// 文字列やコメント、無効コードに含まれる空行と、指示行をまたぐ編集を除きます。
    /// </summary>
    private static bool IsEditable(SyntaxNode root, SourceText text, int first, int next)
    {
        for (int i = first; i < next; i++)
        {
            if (!root.FindTrivia(text.Lines[i].End).IsKind(SyntaxKind.EndOfLineTrivia))
            {
                return false;
            }
        }

        TextSpan span = TextSpan.FromBounds(text.Lines[first - 1].Start, text.Lines[next].End);
        return !root.DescendantTrivia(span).Any(static t => t.IsDirective || t.IsKind(SyntaxKind.DisabledTextTrivia));
    }

    /// <summary>
    /// 空行の前にある構文トークンを取得します。
    /// </summary>
    private static SyntaxToken PreviousToken(SyntaxNode root, int position)
    {
        SyntaxToken token = root.FindToken(position);
        return token.SpanStart >= position ? token.GetPreviousToken() : token;
    }

    /// <summary>
    /// 配列の閉じ括弧と属性リストの末尾を区別します。
    /// </summary>
    private static bool IsAttributeGap(SyntaxNode root, int position)
    {
        SyntaxToken token = PreviousToken(root, position);
        return token.IsKind(SyntaxKind.CloseBracketToken) && token.Parent is AttributeListSyntax;
    }

    /// <summary>
    /// 空白だけの行か判定します。
    /// </summary>
    private static bool IsBlank(TextLine line) => string.IsNullOrWhiteSpace(line.ToString());

    /// <summary>
    /// 同じ行に続く文の直前だけを改行し、行末のブロックコメントは元の位置に残します。
    /// </summary>
    private static TextChange? SplitStatements(SyntaxNode root, SourceText text, int position)
    {
        SyntaxToken token = root.FindToken(position);
        SyntaxToken previous = token.GetPreviousToken();
        if (token.SpanStart != position || !previous.IsKind(SyntaxKind.SemicolonToken)
            || previous.Parent is not StatementSyntax statement)
        {
            return null;
        }

        int start = position;
        while (start > previous.Span.End && text[start - 1] is ' ' or '\t')
        {
            start--;
        }

        // 直前の文も同じ行から切り離す場合は、一連の文の先頭に字下げを合わせます。
        TextLine first = text.Lines.GetLineFromPosition(statement.SpanStart);
        SyntaxToken prior = statement.GetFirstToken().GetPreviousToken();
        while (prior.IsKind(SyntaxKind.SemicolonToken) && first.Span.Contains(prior.Span)
            && prior.Parent is StatementSyntax earlier && earlier.SpanStart < first.Start)
        {
            first = text.Lines.GetLineFromPosition(earlier.SpanStart);
            prior = earlier.GetFirstToken().GetPreviousToken();
        }

        string content = first.ToString();
        string indent = content.Substring(0, content.Length - content.TrimStart().Length);
        string newline = text.ToString(TextSpan.FromBounds(first.End, first.EndIncludingLineBreak));
        return new TextChange(TextSpan.FromBounds(start, position), newline + newline + indent);
    }

    /// <summary>
    /// 同じ行に並ぶ宣言は、直前のメンバーとの間に空白しかない場合だけ分割します。
    /// </summary>
    private static TextChange? SplitMembers(SyntaxNode root, SourceText text, int position)
    {
        SyntaxToken token = root.FindToken(position);
        SyntaxToken previous = token.GetPreviousToken();
        if (token.SpanStart != position || token.Parent?.FirstAncestorOrSelf<MemberDeclarationSyntax>() is not { } member
            || member.SpanStart != position || member.Parent is not ClassDeclarationSyntax owner)
        {
            return null;
        }

        int index = owner.Members.IndexOf(member);
        if (index <= 0 || owner.Members[index - 1].Span.End != previous.Span.End)
        {
            return null;
        }

        TextSpan gap = TextSpan.FromBounds(previous.Span.End, position);
        if (text.ToString(gap).Any(static c => c is not (' ' or '\t')))
        {
            return null;
        }

        TextLine line = text.Lines.GetLineFromPosition(owner.Members[index - 1].SpanStart);
        string content = line.ToString();
        string indent = content.Substring(0, content.Length - content.TrimStart().Length);
        if (line.Span.Contains(owner.OpenBraceToken.Span))
        {
            indent += "    ";
        }

        TextLine sample = text.Lines[0];
        string newline = sample.EndIncludingLineBreak == sample.End
            ? "\n" : text.ToString(TextSpan.FromBounds(sample.End, sample.EndIncludingLineBreak));
        return new TextChange(gap, newline + newline + indent);
    }
}
