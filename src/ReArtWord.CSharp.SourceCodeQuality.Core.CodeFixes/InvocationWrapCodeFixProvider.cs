using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Domain.Formatting;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;

/// <summary>
/// 選択した改行を取り除き、引数の順序と式の表記を保ちます。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(InvocationWrapCodeFixProvider)), Shared]
public sealed class InvocationWrapCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW468"];

    /// <inheritdoc />
    public override FixAllProvider GetFixAllProvider() => FixAllProvider.Create(
        static async (context, document, diagnostics) =>
            (await FixAsync(document, diagnostics, true, context.CancellationToken).ConfigureAwait(false)).Document);

    /// <inheritdoc />
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var result = await FixAsync(context.Document, context.Diagnostics, false, context.CancellationToken).ConfigureAwait(false);
        if (result.Document is null)
        {
            return;
        }

        string title = result.Kind switch
        {
            ListWrapKind.SingleLine => "メソッド名と引数を1行にまとめる",
            ListWrapKind.AfterOpen => "引数を「(」の次の行にまとめる",
            _ => "前後2行の引数をまとめる",
        };
        context.RegisterCodeFix(
            CodeAction.Create(title, _ => Task.FromResult(result.Document), "RAW468.JoinArguments"),
            context.Diagnostics);
    }

    /// <summary>
    /// 同じ呼び出しの診断をまとめて処理し、一括修正では内側の編集で短くなった外側の呼び出しも調べます。
    /// </summary>
    private static async Task<(Document? Document, ListWrapKind Kind)> FixAsync(
        Document document, ImmutableArray<Diagnostic> diagnostics, bool fixAll, CancellationToken cancellationToken)
    {
        SyntaxNode? root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return default;
        }

        HashSet<TextSpan> selected = [];
        HashSet<InvocationExpressionSyntax> calls = [];
        foreach (Diagnostic diagnostic in diagnostics)
        {
            TextSpan span = diagnostic.Location.SourceSpan;
            if (diagnostic.Location.SourceTree == root.SyntaxTree && selected.Add(span)
                && root.FindToken(span.Start).Parent?.FirstAncestorOrSelf<InvocationExpressionSyntax>(
                    call => call.Span.Contains(span)) is { } call)
            {
                calls.Add(call);
            }
        }

        InvocationLayout layout = new(document.Project.AnalyzerOptions, cancellationToken);
        Document updated = document;
        ListWrapKind kind = default;
        while (calls.Count > 0)
        {
            CallerArgumentExpressionGuard? caller = await CallerArgumentExpressionGuard.CreateAsync(updated, cancellationToken).ConfigureAwait(false);
            if (caller is null)
            {
                return default;
            }

            SourceText text = await updated.GetTextAsync(cancellationToken).ConfigureAwait(false);
            List<TextChange> changes = [];
            SortedSet<int> parents = [];
            foreach (InvocationExpressionSyntax call in calls)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (layout.Measure(call, text, cancellationToken) is not { } list)
                {
                    continue;
                }

                int initialCount = changes.Count;
                foreach (var join in list.FindJoins(CanJoin))
                {
                    kind = list.Kind;
                    changes.AddRange(list.GetChanges(join.Gap));
                }

                if (fixAll && changes.Count > initialCount)
                {
                    // 途中に折り返しのない呼び出しがあっても、その外側が1行に収まる場合があります。
                    foreach (ArgumentListSyntax outer in call.Ancestors().OfType<ArgumentListSyntax>())
                    {
                        if (outer.Parent is InvocationExpressionSyntax)
                        {
                            parents.Add(outer.SpanStart);
                        }
                    }
                }
            }

            bool CanJoin(TextSpan span) => (updated != document || selected.Contains(span)) && !caller.IsCaptured(root, span);

            if (changes.Count == 0)
            {
                break;
            }

            changes.Sort(static (x, y) => x.Span.Start.CompareTo(y.Span.Start));
            updated = updated.WithText(text.WithChanges(changes));
            SyntaxNode? next = await updated.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
            if (next is null || !SyntaxFactory.AreEquivalent(root, next))
            {
                return default;
            }

            root = next;
            calls = FindParents(root, parents, changes);
        }

        return updated == document ? default
            : (await TernaryColumnAlignment.PreserveAsync(document, updated, cancellationToken).ConfigureAwait(false), kind);
    }

    /// <summary>
    /// 先行する編集の増減を反映し、外側の開き括弧を修正後の構文木で探します。
    /// </summary>
    private static HashSet<InvocationExpressionSyntax> FindParents(SyntaxNode root, SortedSet<int> positions, List<TextChange> changes)
    {
        HashSet<InvocationExpressionSyntax> calls = [];
        int index = 0;
        int offset = 0;
        foreach (int position in positions)
        {
            while (index < changes.Count && changes[index].Span.Start < position)
            {
                TextChange change = changes[index++];
                offset += change.NewText!.Length - change.Span.Length;
            }

            if (root.FindToken(position + offset).Parent?.Parent is InvocationExpressionSyntax parent)
            {
                calls.Add(parent);
            }
        }

        return calls;
    }
}
