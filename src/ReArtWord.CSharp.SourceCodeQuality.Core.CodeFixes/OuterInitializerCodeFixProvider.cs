using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;

/// <summary>
/// 閉じ丸括弧と外側の初期化子の間から空白と改行だけを取り除きます。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(OuterInitializerCodeFixProvider)), Shared]
public sealed class OuterInitializerCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW467"];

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
                CodeAction.Create("外側の初期化子を閉じ丸括弧の直後に置く", _ => Task.FromResult(updated), "RAW467.OuterInitializer"),
                context.Diagnostics);
        }
    }

    /// <summary>
    /// 入れ子の初期化子も修正前の文書で位置を確認し、式の文字列が呼び出し先に渡る箇所を除外します。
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

        Dictionary<TextSpan, TextChange> changes = [];
        foreach (Diagnostic diagnostic in diagnostics)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TextSpan span = diagnostic.Location.SourceSpan;
            if (diagnostic.Location.SourceTree == root.SyntaxTree && span.Start > 0
                && root.FindToken(span.Start - 1).Parent?.Parent is BaseObjectCreationExpressionSyntax creation
                && OuterInitializerLayout.GetGap(creation, cancellationToken) == span && !caller.IsCaptured(root, span))
            {
                changes[span] = new TextChange(span, string.Empty);
            }
        }

        if (changes.Count == 0)
        {
            return null;
        }

        SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        Document updated = document.WithText(text.WithChanges(changes.Values));

        // 診断範囲外にあるコロンの字下げまで変更しなければならない場合は、修正を見送ります。
        return await TernaryColumnAlignment.PreserveAsync(document, updated, cancellationToken, allowIndentChange: false)
            .ConfigureAwait(false);
    }
}
