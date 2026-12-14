using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Tests;

/// <summary>
/// 利用先の文書で診断から修正操作を取得し、変更後のコンパイルと再解析を検証します。
/// </summary>
internal sealed class CodeFixTest(CodeFixProvider provider, params DiagnosticAnalyzer[] analyzers) : IDisposable
{
    private readonly AdhocWorkspace workspace = new();

    /// <summary>
    /// 言語版とファイル別の設定を指定できる検証用の文書を作ります。
    /// </summary>
    public Document Create(string source, LanguageVersion version = LanguageVersion.Default, string? config = null, string file = "Target.cs")
    {
        string directory = Path.Combine(Path.GetTempPath(), "Sample");
        Project project = workspace.AddProject("Sample", LanguageNames.CSharp)
            .WithParseOptions(new CSharpParseOptions(version))
            .WithCompilationOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .AddMetadataReference(MetadataReference.CreateFromFile(typeof(object).Assembly.Location));
        if (config is not null)
        {
            project = project.AddAnalyzerConfigDocument(".editorconfig", SourceText.From(config), filePath: Path.Combine(directory, ".editorconfig")).Project;
        }

        return project.AddDocument(file, source, filePath: Path.Combine(directory, file));
    }

    /// <summary>
    /// コンパイルエラーがないことを確かめ、対象文書の診断を位置順に返します。
    /// </summary>
    public async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(Document document)
    {
        Compilation? compilation = await document.Project.GetCompilationAsync().ConfigureAwait(false);
        Assert.NotNull(compilation);
        Assert.Empty(compilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error));
        ImmutableArray<Diagnostic> diagnostics = await compilation.WithAnalyzers([.. analyzers], document.Project.AnalyzerOptions)
            .GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
        Assert.DoesNotContain(diagnostics, static d => d.Id == "AD0001");
        SyntaxTree? tree = await document.GetSyntaxTreeAsync().ConfigureAwait(false);
        return [.. diagnostics.Where(d => d.Location.SourceTree == tree).OrderBy(static d => d.Location.SourceSpan.Start)];
    }

    /// <summary>
    /// 同じ範囲で報告された診断に対する操作を取得します。
    /// </summary>
    public async Task<List<CodeAction>> ActionsAsync(Document document, params Diagnostic[] diagnostics)
    {
        List<CodeAction> actions = [];
        CodeFixContext context = new(document, diagnostics[0].Location.SourceSpan, [.. diagnostics],
            (action, _) => actions.Add(action), CancellationToken.None);
        await provider.RegisterCodeFixesAsync(context).ConfigureAwait(false);
        Assert.All(actions, static action => Assert.False(string.IsNullOrWhiteSpace(action.EquivalenceKey)));
        return actions;
    }

    /// <summary>
    /// 文書単位の一括修正を実際のホストと同じ入口から適用します。
    /// </summary>
    public async Task<Document> ApplyAllAsync(Document document, ImmutableArray<Diagnostic> diagnostics)
    {
        CodeAction action = Assert.Single(await ActionsAsync(document, diagnostics[0]).ConfigureAwait(false));
        FixAllProvider? fixer = provider.GetFixAllProvider();
        Assert.NotNull(fixer);
        FixAllContext context = new(document, provider, FixAllScope.Document, action.EquivalenceKey,
            provider.FixableDiagnosticIds, new DocumentDiagnostics(diagnostics), CancellationToken.None);
        CodeAction? fix = await fixer.GetFixAsync(context).ConfigureAwait(false);
        Assert.NotNull(fix);
        return await ApplyAsync(document, fix).ConfigureAwait(false);
    }

    /// <summary>
    /// 変更されたソリューションから元の文書に対応する文書を取り出します。
    /// </summary>
    public static async Task<Document> ApplyAsync(Document document, CodeAction action)
    {
        var operations = await action.GetOperationsAsync(CancellationToken.None).ConfigureAwait(false);
        ApplyChangesOperation changes = Assert.Single(operations.OfType<ApplyChangesOperation>());
        return changes.ChangedSolution.GetDocument(document.Id)!;
    }

    /// <summary>
    /// 個別適用と一括適用で文書全体が期待どおりになり、再解析で修正が不要になることを確認します。
    /// </summary>
    public async Task VerifyAsync(Document document, string expected, bool fixAll = true)
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(document).ConfigureAwait(false);
        Assert.NotEmpty(diagnostics);
        if (fixAll)
        {
            Document batch = await ApplyAllAsync(document, diagnostics).ConfigureAwait(false);
            Assert.Equal(expected, (await batch.GetTextAsync().ConfigureAwait(false)).ToString());
            Assert.Empty(await AnalyzeAsync(batch).ConfigureAwait(false));
        }

        int remaining = diagnostics.Length;
        while (!diagnostics.IsEmpty)
        {
            Assert.True(remaining-- > 0, "再解析しても修正が完了しません。");
            var sameSpan = diagnostics.Where(d => d.Location.SourceSpan == diagnostics[0].Location.SourceSpan);
            CodeAction action = Assert.Single(await ActionsAsync(document, [.. sameSpan]).ConfigureAwait(false));
            document = await ApplyAsync(document, action).ConfigureAwait(false);
            diagnostics = await AnalyzeAsync(document).ConfigureAwait(false);
        }

        Assert.Equal(expected, (await document.GetTextAsync().ConfigureAwait(false)).ToString());
    }

    /// <inheritdoc />
    public void Dispose() => workspace.Dispose();

    /// <summary>
    /// 文書内の実際の診断を一括修正に渡します。
    /// </summary>
    private sealed class DocumentDiagnostics(ImmutableArray<Diagnostic> diagnostics) : FixAllContext.DiagnosticProvider
    {
        /// <inheritdoc />
        public override Task<IEnumerable<Diagnostic>> GetDocumentDiagnosticsAsync(Document document, CancellationToken cancellationToken)
            => Task.FromResult(diagnostics.AsEnumerable());

        /// <inheritdoc />
        public override Task<IEnumerable<Diagnostic>> GetProjectDiagnosticsAsync(Project project, CancellationToken cancellationToken)
            => Task.FromResult(Enumerable.Empty<Diagnostic>());

        /// <inheritdoc />
        public override Task<IEnumerable<Diagnostic>> GetAllDiagnosticsAsync(Project project, CancellationToken cancellationToken)
            => Task.FromResult(diagnostics.AsEnumerable());
    }
}
