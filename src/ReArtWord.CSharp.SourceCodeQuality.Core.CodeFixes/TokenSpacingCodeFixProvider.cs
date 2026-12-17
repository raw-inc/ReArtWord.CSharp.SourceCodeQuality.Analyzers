using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;

/// <summary>
/// 連続スペースと演算子・カンマの前後をトークンの境界ごとに修正します。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(TokenSpacingCodeFixProvider)), Shared]
public sealed class TokenSpacingCodeFixProvider : CodeFixProvider
{
    private const string EquivalenceKey = "RAW457.NormalizeSpaces";

    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW457", "RAW458", "RAW459"];

    /// <inheritdoc />
    public override FixAllProvider GetFixAllProvider() => FixAllProvider.Create(
        static (context, document, diagnostics) => FixAsync(document, diagnostics, context.CancellationToken));

    /// <inheritdoc />
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        Document document = context.Document;
        Document? updated = await FixAsync(document, context.Diagnostics, context.CancellationToken).ConfigureAwait(false);
        if (updated is not null)
        {
            context.RegisterCodeFix(
                CodeAction.Create("トークン間の空白を整える", _ => Task.FromResult(updated), EquivalenceKey),
                context.Diagnostics);
        }
    }

    /// <summary>
    /// 複数の診断が同じ空白を指しても、元のトークン間の範囲ごとに1回だけ編集します。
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
        SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<TextSpan, TextChange> changes = [];
        foreach (Diagnostic diagnostic in diagnostics)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TextSpan span = diagnostic.Location.SourceSpan;
            if (diagnostic.Location.SourceTree != root.SyntaxTree)
            {
                continue;
            }

            if (diagnostic.Id == "RAW457")
            {
                if (span.Start > 0 && span.Length == 2)
                {
                    SyntaxToken left = root.FindToken(span.Start - 1);
                    SyntaxToken right = left.GetNextToken(includeZeroWidth: true);
                    if (left.Span.End == span.Start && right.SpanStart >= span.End)
                    {
                        SetGap(left, right, spacesOnly: true);
                    }
                }

                continue;
            }

            SyntaxToken token = root.FindToken(span.Start);
            if (token.Span != span || token.IsMissing)
            {
                continue;
            }

            SyntaxToken next = token.GetNextToken(includeZeroWidth: true);
            SetGap(token.GetPreviousToken(includeZeroWidth: true), token);
            if (!token.IsKind(SyntaxKind.CommaToken)
                || next.Kind() is not (SyntaxKind.CloseParenToken or SyntaxKind.CloseBraceToken or SyntaxKind.CloseBracketToken))
            {
                SetGap(token, next);
            }
        }

        if (changes.Count == 0)
        {
            return null;
        }

        Document updated = document.WithText(text.WithChanges(changes.Values));
        SyntaxNode? result = await updated.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        return SyntaxFactory.AreEquivalent(root, result)
            ? await TernaryColumnAlignment.PreserveAsync(document, updated, cancellationToken).ConfigureAwait(false)
            : null;

        void SetGap(SyntaxToken left, SyntaxToken right, bool spacesOnly = false)
        {
            if (left.RawKind == 0 || right.RawKind == 0 || left.IsMissing || right.IsMissing || right.IsKind(SyntaxKind.EndOfFileToken))
            {
                return;
            }

            TextSpan gap = TextSpan.FromBounds(left.Span.End, right.SpanStart);
            string original = text.ToString(gap);
            if (original.Any(c => c != ' ' && (spacesOnly || c != '\t')))
            {
                return;
            }

            bool remove = right.IsKind(SyntaxKind.CommaToken)
                || BraceCodeFixProvider.TryGetJoinGap(right, text, model.Compilation, out TextSpan join) && join == gap;
            string target = remove ? string.Empty : " ";
            if (original != target && !caller.IsCaptured(root, gap))
            {
                changes[gap] = new TextChange(gap, target);
            }
        }
    }
}
