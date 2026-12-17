using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 実行形式で暗黙に生成される起動処理と、明示的な Main を区別します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW153TopLevelStatementTests
{
    /// <summary>
    /// 最初の文の先頭トークンだけを示し、別ファイルの型や後続の文を報告しません。
    /// </summary>
    /// <param name="code">起動処理です。</param>
    /// <param name="token">診断対象のトークンです。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("int count = args.Length; return count;", "int")]
    [InlineData("Array.Sort(args); Array.Reverse(args);", "Array")]
    [InlineData("await Task.Yield(); return args.Length;", "await")]
    [InlineData("return 1; public partial class Program { }", "return")]
    [InlineData("static int Get() => 0; return Get();", "static")]
    [InlineData("return 0; class Other { static void Main() { } }", "return")]
    [InlineData("using var input = new System.IO.MemoryStream();", "using")]
    public async Task 最初の文だけを報告する(string code, string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        const string prefix = "using System;\r\nusing System.Threading.Tasks;\r\n// 起動処理\r\n";
        const string path = "/src/Bootstrap.cs";
        string source = prefix + code;
        CSharpCompilation compilation = Create(source, path, OutputKind.ConsoleApplication)
            .AddSyntaxTrees(CSharpSyntaxTree.ParseText("class Helper { }", path: "/src/Program.cs"));

        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(compilation);
        Diagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(path, diagnostic.Location.GetLineSpan().Path);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW153", source, prefix.Length, token);
    }

    /// <summary>
    /// 実行形式とファイルの適用範囲を確認します。
    /// </summary>
    /// <param name="path">ファイル名です。</param>
    /// <param name="assembly">利用先のアセンブリ名です。</param>
    /// <param name="kind">出力の種類です。</param>
    /// <param name="count">期待する診断数です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("/src/Program.cs", "App", OutputKind.ConsoleApplication, 1)]
    [InlineData("/src/App.cs", "App", OutputKind.WindowsApplication, 1)]
    [InlineData("/src/Start.cs", "App", OutputKind.WindowsRuntimeApplication, 1)]
    [InlineData("/tests/Start.cs", "App", OutputKind.ConsoleApplication, 0)]
    [InlineData("/src/Start.cs", "App.Tests", OutputKind.ConsoleApplication, 0)]
    [InlineData("/obj/Start.cs", "App", OutputKind.ConsoleApplication, 0)]
    [InlineData("/src/Start.g.cs", "App", OutputKind.ConsoleApplication, 0)]
    public async Task 実行形式と適用範囲を区別する(string path, string assembly, OutputKind kind, int count)
    {
        CSharpCompilation compilation = Create("return 0;", path, kind, assembly, LanguageVersion.CSharp9);
        Assert.Equal(count, (await AnalyzeAsync(compilation)).Length);
    }

    /// <summary>
    /// 明示した起動処理、名前空間やアセンブリ属性などの宣言は報告しません。
    /// </summary>
    /// <param name="entry">Main の宣言です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("static void Main() { int Run() => 1; _ = Run(); }")]
    [InlineData("static int Main(string[] args) => args.Length;")]
    [InlineData("static async Task Main() { await Task.Yield(); }")]
    [InlineData("static async Task<int> Main(string[] args) { await Task.Yield(); return args.Length; }")]
    public async Task 明示したMainは許可する(string entry)
    {
        string source = $$"""
            global using System.Threading.Tasks;
            [assembly: System.CLSCompliant(false)]
            #if DISABLED
            return 42;
            #endif
            namespace Example;
            internal class Entry { {{entry}} }
            """;
        Assert.Empty(await AnalyzeAsync(Create(source, "Program.cs", OutputKind.ConsoleApplication)));
    }

    /// <summary>
    /// ライブラリとスクリプトは対象外です。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task ライブラリとスクリプトを除外する()
    {
        Assert.Empty(await AnalyzeAsync(Create("class C { }", "Program.cs", OutputKind.DynamicallyLinkedLibrary)));
        CSharpCompilation script = CSharpCompilation.CreateScriptCompilation(
            "Script",
            CSharpSyntaxTree.ParseText("int count = 42;", new CSharpParseOptions(kind: SourceCodeKind.Script), "Init.csx"),
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)]);
        Assert.Empty(await AnalyzeAsync(script));
    }

    private static CSharpCompilation Create(
        string source, string path, OutputKind kind, string assembly = "App", LanguageVersion version = LanguageVersion.Default)
    {
        return CSharpCompilation.Create(
            assembly,
            [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(version), path)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(kind));
    }

    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(CSharpCompilation compilation)
    {
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        return compilation.WithAnalyzers([new TopLevelStatementAnalyzer()]).GetAnalyzerDiagnosticsAsync();
    }
}
