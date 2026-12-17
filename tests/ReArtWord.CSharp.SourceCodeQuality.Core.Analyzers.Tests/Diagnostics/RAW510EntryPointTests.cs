using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// エントリーポイントと通常の同名メソッドで、引数・命名の診断を区別します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW510EntryPointTests
{
    /// <summary>
    /// 起動時に名前や引数を変更できない Main を正しい実行形式で検証します。
    /// </summary>
    /// <param name="declaration">エントリーポイントの宣言です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("static void Main(string[] args) { }")]
    [InlineData("static int Main() => 0;")]
    [InlineData("static Task Main() => Task.CompletedTask;")]
    [InlineData("static async Task Main(string[] args) { await Task.Yield(); }")]
    [InlineData("static async Task<int> @Main() { await Task.Yield(); return 0; }")]
    [InlineData("static async Task<int> Main(string[] args) { await Task.Yield(); return args.Length; }")]
    [InlineData("static unsafe int Main() => 0;")]
    [InlineData("static async Task Main() { unsafe { } await Task.Yield(); }")]
    public async Task 起動メソッドの名前と引数は変更しない(string declaration)
    {
        Assert.Empty(await AnalyzeAsync("class Entry { " + declaration + " }"));
    }

    /// <summary>
    /// 起動メソッドの部分宣言と実装を同じ契約として扱います。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task 部分メソッドのMainは実装側でも除外する()
    {
        const string source = """
            partial class Entry
            {
                public static partial Task Main();
                public static async partial Task Main() { await Task.Yield(); }
            }
            """;

        Assert.Empty(await AnalyzeAsync(source));
    }

    /// <summary>
    /// 起動クラスに指定されなかった Main には通常の規則を適用します。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task 起動対象に選ばれたMainだけを除外する()
    {
        const string source = """
            class Other
            {
                static async Task Main() { await Task.Yield(); }
            }
            class Entry
            {
                static async Task Main() { await Task.Yield(); }
            }
            """;

        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source, mainTypeName: "Entry");

        Assert.Equal(["RAW510", "RAW601"], diagnostics.Select(d => d.Id).Order());
        Assert.All(diagnostics, d => Assert.Equal(2, d.Location.GetLineSpan().StartLinePosition.Line));
    }

    /// <summary>
    /// ライブラリの Main が契約違反の検査をすり抜けないことを確認します。
    /// </summary>
    /// <param name="declaration">通常のメソッド宣言です。</param>
    /// <param name="expected">期待する診断IDです。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("static async Task Main() { await Task.Yield(); }", "RAW510,RAW601")]
    [InlineData("static unsafe int Main() => 0;", "RAW610")]
    [InlineData("static async Task Main() { unsafe { } await Task.Yield(); }", "RAW510,RAW611")]
    public async Task ライブラリのMainは検査する(string declaration, string expected)
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(
            "class Entry { " + declaration + " }", OutputKind.DynamicallyLinkedLibrary);

        Assert.Equal(expected, string.Join(',', diagnostics.Select(d => d.Id).Order()));
    }

    /// <summary>
    /// Main の内部の処理には、起動メソッドに対する例外を適用しません。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task 起動メソッド内のタスク破棄は検出する()
    {
        const string source = "class Entry { static async Task Main() { Task.Delay(1); await Task.Yield(); } }";
        Assert.Equal("RAW511", Assert.Single(await AnalyzeAsync(source)).Id);
    }

    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(
        string source, OutputKind kind = OutputKind.ConsoleApplication, string? mainTypeName = null)
    {
        CSharpCompilation compilation = CSharpCompilation.Create(
            "Client",
            [CSharpSyntaxTree.ParseText("using System.Threading.Tasks; " + source, path: "Entry.cs")],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(kind, mainTypeName: mainTypeName, allowUnsafe: true));

        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
        return compilation.WithAnalyzers([new AsyncContractAnalyzer(), new MethodNamingSuffixAnalyzer()])
            .GetAnalyzerDiagnosticsAsync();
    }
}
