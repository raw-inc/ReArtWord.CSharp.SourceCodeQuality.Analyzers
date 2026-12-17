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
/// 仮引数の表記と順序を保ったまま、選択した改行を取り除きます。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(DeclarationWrapCodeFixProvider)), Shared]
public sealed class DeclarationWrapCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW469"];

    /// <inheritdoc />
    public override FixAllProvider GetFixAllProvider() => FixAllProvider.Create(
        static async (context, document, diagnostics) =>
            (await FixAsync(document, diagnostics, context.CancellationToken).ConfigureAwait(false)).Document);

    /// <inheritdoc />
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var result = await FixAsync(context.Document, context.Diagnostics, context.CancellationToken).ConfigureAwait(false);
        if (result.Document is null)
        {
            return;
        }

        string title = result.Kind switch
        {
            ListWrapKind.SingleLine => "メソッド名と仮引数を1行にまとめる",
            ListWrapKind.AfterOpen => "仮引数を「(」の次の行にまとめる",
            _ => "前後2行の仮引数をまとめる",
        };
        context.RegisterCodeFix(
            CodeAction.Create(title, _ => Task.FromResult(result.Document), "RAW469.JoinParameters"),
            context.Diagnostics);
    }

    /// <summary>
    /// 同じ宣言の診断をまとめて処理し、RAW452 が有効な箇所では開き波括弧の位置も整えます。
    /// </summary>
    private static async Task<(Document? Document, ListWrapKind Kind)> FixAsync(Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
    {
        SyntaxNode? root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return default;
        }

        HashSet<TextSpan> selected = [];
        HashSet<MethodDeclarationSyntax> methods = [];
        foreach (Diagnostic diagnostic in diagnostics)
        {
            TextSpan span = diagnostic.Location.SourceSpan;
            if (diagnostic.Location.SourceTree == root.SyntaxTree && selected.Add(span)
                && root.FindToken(span.Start).Parent?.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { } method)
            {
                methods.Add(method);
            }
        }

        DeclarationLayout layout = new(document.Project.AnalyzerOptions, cancellationToken);
        SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        List<TextChange> changes = [];
        ListWrapKind kind = default;
        Compilation? compilation = null;
        foreach (MethodDeclarationSyntax method in methods)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (layout.Measure(method, text, cancellationToken) is not { } list)
            {
                continue;
            }

            int initialCount = changes.Count;
            foreach (var join in list.FindJoins(selected.Contains))
            {
                kind = list.Kind;
                changes.AddRange(list.GetChanges(join.Gap));
            }

            if (changes.Count == initialCount || method.Body is null)
            {
                continue;
            }

            compilation ??= await document.Project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
            bool wrapped = list.Kind != ListWrapKind.SingleLine;
            if (compilation is not null && BraceCodeFixProvider.GetMethodBraceChange(method, wrapped, text, compilation) is { } brace)
            {
                changes.Add(brace);
            }
        }

        if (changes.Count == 0)
        {
            return default;
        }

        Document updated = document.WithText(text.WithChanges(changes));
        SyntaxNode? result = await updated.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        return result is not null && SyntaxFactory.AreEquivalent(root, result)
            ? (await TernaryColumnAlignment.PreserveAsync(document, updated, cancellationToken).ConfigureAwait(false), kind)
            : default;
    }
}
