using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;

/// <summary>
/// 同じ行のトークン間にある連続スペースをまとめて修正します。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(TokenSpacingCodeFixProvider)), Shared]
public sealed class TokenSpacingCodeFixProvider : CodeFixProvider
{
    private const string EquivalenceKey = "RAW457.NormalizeSpaces";

    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW457"];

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
                CodeAction.Create("連続するスペースを整える", _ => Task.FromResult(updated), EquivalenceKey),
                context.Diagnostics);
        }
    }

    /// <summary>
    /// 診断は先頭の2文字だけを指すため、隣り合うトークンから空白の範囲を取り直します。
    /// </summary>
    private static async Task<Document?> FixAsync(
        Document document,
        ImmutableArray<Diagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        SyntaxNode? root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return null;
        }

        SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<TextSpan, TextChange> changes = [];
        foreach (Diagnostic diagnostic in diagnostics)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TextSpan span = diagnostic.Location.SourceSpan;
            if (diagnostic.Location.SourceTree != root.SyntaxTree || span.Start == 0 || span.Length != 2)
            {
                continue;
            }

            SyntaxToken left = root.FindToken(span.Start - 1);
            SyntaxToken right = left.GetNextToken(includeZeroWidth: true);
            if (left.Span.End != span.Start || right.SpanStart < span.End || right.IsMissing || right.IsKind(SyntaxKind.EndOfFileToken))
            {
                continue;
            }

            TextSpan gap = TextSpan.FromBounds(left.Span.End, right.SpanStart);
            if (text.ToString(gap).All(static c => c == ' '))
            {
                // カンマの直前には RAW459 が要求する空白なしの形を使います。
                changes[gap] = new TextChange(gap, right.IsKind(SyntaxKind.CommaToken) ? string.Empty : " ");
            }
        }

        return changes.Count == 0 ? null : document.WithText(text.WithChanges(changes.Values));
    }
}
