using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;

/// <summary>
/// or の直下にある and パターンの範囲を括弧で明示します。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(LogicalPatternCodeFixProvider)), Shared]
public sealed class LogicalPatternCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW463"];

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
                CodeAction.Create("and で結んだ条件を括弧で囲む", _ => Task.FromResult(updated), "RAW463.LogicalPattern"),
                context.Diagnostics);
        }
    }

    /// <summary>
    /// 構文木のまとまりを維持し、同じ and の連鎖には1組だけ括弧を追加します。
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

        HashSet<BinaryPatternSyntax> targets = [];
        foreach (Diagnostic diagnostic in diagnostics)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (diagnostic.Location.SourceTree == root.SyntaxTree && !caller.IsCaptured(root, diagnostic.Location.SourceSpan)
                && root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is BinaryPatternSyntax pattern
                && IsTarget(pattern) && !pattern.ContainsDiagnostics && !pattern.ContainsDirectives && FitsDepthLimit(pattern))
            {
                targets.Add(pattern);
            }
        }

        if (targets.Count == 0)
        {
            return null;
        }

        SyntaxNode updated = root.ReplaceNodes(targets, static (_, pattern) =>
            SyntaxFactory.ParenthesizedPattern(pattern.WithoutTrivia()).WithTriviaFrom(pattern));
        SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        Document candidate = document.WithText(KeepConditionalColumns(root, text, updated, caller, cancellationToken));
        SyntaxNode? parsed = await candidate.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        return parsed is not null && Shape(updated).SequenceEqual(Shape(parsed)) ? candidate : null;

        static IEnumerable<(int Kind, string? Text)> Shape(SyntaxNode node) =>
            node.DescendantNodesAndTokens().Select(static item => (item.RawKind, item.IsToken ? item.AsToken().Text : null));
    }

    /// <summary>
    /// 括弧を追加した行の疑問符と同じ桁数だけ、対応するコロンも右に移動します。
    /// </summary>
    private static SourceText KeepConditionalColumns(
        SyntaxNode root, SourceText before, SyntaxNode updated, CallerArgumentExpressionGuard caller, CancellationToken token)
    {
        SourceText after = updated.GetText();
        var original = root.DescendantNodes().OfType<ConditionalExpressionSyntax>();
        var grouped = updated.DescendantNodes().OfType<ConditionalExpressionSyntax>();
        var pairs = original.Zip(grouped, static (a, b) => (Original: a, Grouped: b));
        Dictionary<int, int> shifts = [];
        List<TextChange> changes = [];
        foreach (var pair in pairs.OrderBy(static p => p.Grouped.ColonToken.SpanStart))
        {
            token.ThrowIfCancellationRequested();
            ConditionalExpressionSyntax expression = pair.Grouped;
            if (expression.ContainsDiagnostics || expression.ContainsDirectives)
            {
                continue;
            }

            LinePosition oldQuestion = before.Lines.GetLinePosition(pair.Original.QuestionToken.SpanStart);
            LinePosition question = after.Lines.GetLinePosition(expression.QuestionToken.SpanStart);
            int colon = expression.ColonToken.SpanStart;
            TextLine line = after.Lines.GetLineFromPosition(colon);
            // 偽側の式が同じ行に続くときは、先に移動したコロンの分も加算します。
            shifts.TryGetValue(question.Line, out int inherited);
            int shift = question.Character - oldQuestion.Character + inherited;
            if (shift > 0 && question.Line != line.LineNumber
                && !caller.IsCaptured(root, pair.Original.ColonToken.Span)
                && after.ToString(TextSpan.FromBounds(line.Start, colon)).All(static c => c == ' '))
            {
                changes.Add(new TextChange(new TextSpan(colon, 0), new string(' ', shift)));
                shifts[line.LineNumber] = shift;
            }
        }

        return changes.Count == 0 ? after : after.WithChanges(changes);
    }

    /// <summary>
    /// 既存の括弧や not の外側までは編集しません。
    /// </summary>
    private static bool IsTarget(PatternSyntax pattern) =>
        pattern.IsKind(SyntaxKind.AndPattern) && pattern.Parent.IsKind(SyntaxKind.OrPattern);

    /// <summary>
    /// RAW464 と同じパターンの範囲で、上位と下位の候補を同時に囲んでも2段以内か確認します。
    /// </summary>
    private static bool FitsDepthLimit(BinaryPatternSyntax pattern)
    {
        int depth = 1;
        for (SyntaxNode? parent = pattern.Parent; parent is PatternSyntax ancestor; parent = ancestor.Parent)
        {
            if (ancestor is ParenthesizedPatternSyntax || IsTarget(ancestor))
            {
                depth++;
            }
        }

        return depth <= 2 && FitsBelow(pattern, depth);

        static bool FitsBelow(PatternSyntax current, int level)
        {
            foreach (PatternSyntax child in current.ChildNodes().OfType<PatternSyntax>())
            {
                int next = child is ParenthesizedPatternSyntax || IsTarget(child) ? level + 1 : level;
                if (next > 2 || !FitsBelow(child, next))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
