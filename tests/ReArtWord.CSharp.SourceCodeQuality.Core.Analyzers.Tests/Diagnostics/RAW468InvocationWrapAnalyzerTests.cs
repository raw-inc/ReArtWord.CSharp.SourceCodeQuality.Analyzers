using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// メソッド呼び出しの計測範囲、設定と適用範囲を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW468InvocationWrapAnalyzerTests
{
    private const string SingleLine = "メソッド名から「)」までを1行にまとめてください。";
    private const string AfterOpen = "すべての引数を「(」の次の行にまとめてください。";

    /// <summary>
    /// 63・64・65桁で、レシーバー、代入先、awaitと後続の呼び出しを計測に含めません。
    /// </summary>
    [Theory]
    [InlineData("reportDir", SingleLine)]
    [InlineData("outputPath", SingleLine)]
    [InlineData("archivePath", AfterOpen)]
    public async Task RAW468_メソッド名から閉じ括弧までの幅で判定する(string path, string message)
    {
        string source = $$"""
            using System.Threading.Tasks;
            class Store
            {
                Task<int> ArchiveDailyData(params int[] values) => Task.FromResult(1);
                async Task Save(Store destination, int branchCode, int reportName, int reportDate, int {{path}})
                {
                    int saved = await destination.ArchiveDailyData  (
                        branchCode   ,reportName, reportDate,
                        {{path}}   ).ConfigureAwait(false);
                }
            }
            """;
        Diagnostic diagnostic = Assert.Single(await AnalyzeAsync(source));
        Assert.Equal("RAW468", diagnostic.Id);
        Assert.Equal("可読性", diagnostic.Descriptor.Category);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(message, diagnostic.GetMessage(CultureInfo.InvariantCulture));
        int start = source.IndexOf(message == SingleLine ? "  (\n" : "reportDate,\n", StringComparison.Ordinal);
        Assert.Equal(new TextSpan(source.IndexOf('\n', start), 1), diagnostic.Location.SourceSpan);
    }

    /// <summary>
    /// プロジェクトと共通設定の順に正の整数を探し、無効なら既定値で検査します。
    /// </summary>
    [Theory]
    [InlineData("11", "10", SingleLine)]
    [InlineData("10", "11", AfterOpen)]
    [InlineData("0", "10", AfterOpen)]
    [InlineData("-1", "10", AfterOpen)]
    [InlineData("10.5", "10", AfterOpen)]
    [InlineData("2147483648", "10", AfterOpen)]
    [InlineData("invalid", "0", SingleLine)]
    [InlineData("", "-10", SingleLine)]
    [InlineData("4", "11", null)]
    public async Task RAW468_設定の優先順と無効値を区別する(string project, string props, string? expected)
    {
        const string source = "class C { void Track(int x, int y) => Track(\n  1,\n  2); }";
        var diagnostics = await AnalyzeAsync(source, new Dictionary<string, string>
        {
            ["App.csproj"] = Settings(project),
            ["Common.props"] = Settings(props),
        });
        if (expected is null)
        {
            Assert.Empty(diagnostics);
        }
        else
        {
            Assert.Equal(expected, Assert.Single(diagnostics).GetMessage(CultureInfo.InvariantCulture));
        }
    }

    /// <summary>
    /// 長い1行は許可し、引数部分が65桁で結合できない分割も変更しません。
    /// </summary>
    [Theory]
    [InlineData("123456789, 223456789, 323456789, 423456789, 523456789, 623456789")]
    [InlineData("\n123456789, 223456789, 323456789,\n423456789, 523456789, 623456789")]
    [InlineData("\n123456789,\n223456789, 323456789, 423456789, 523456789, 623456789")]
    [InlineData("\n123456789, 223456789, 323456789, 423456789, 523456789,\n623456789")]
    [InlineData("\n123456789,\n223456789,\n323456789", "16")]
    [InlineData("\n123456789,\n223456789,\n323456789\n", "20")]
    [InlineData("\n123456789, 223456789", "21")]
    [InlineData("\n123456789\n", "9")]
    public async Task RAW468_まとめられない引数行と妥当な折り返しを許可する(string values, string threshold = "64")
    {
        string source = $"class C {{ void RecordSale(params int[] amounts) => RecordSale({values}); }}";
        Assert.Empty(await AnalyzeAsync(source, new Dictionary<string, string> { ["App.csproj"] = Settings(threshold) }));
    }

    /// <summary>
    /// 利用先のテストは対象に含め、生成コードとCore自身の解析テストは対象にしません。
    /// </summary>
    [Theory]
    [InlineData("/repo/tests/App.Tests/Report.cs", "App.Tests", 1)]
    [InlineData("/repo/tests/Report.cs", "App", 1)]
    [InlineData("/repo/tests/ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests/Report.cs", "App", 0)]
    [InlineData("/repo/source/Report.cs", "ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests", 0)]
    [InlineData("/repo/source/Report.g.cs", "App", 0)]
    [InlineData("/repo/obj/Report.cs", "App", 0)]
    public async Task RAW468_適用範囲を区別する(string file, string assembly, int count)
    {
        const string source = "class C { void Add(int a) => Add(\n  1); }";
        var diagnostics = await AnalyzerTestHelper.AnalyzeAsync(source, new InvocationWrapAnalyzer(), file, assembly);
        Assert.Equal(count, diagnostics.Count);
        Assert.All(diagnostics, static d => Assert.Equal("RAW468", d.Id));
    }

    /// <summary>
    /// 宣言やオブジェクト生成、メソッド名のない呼び出し、引数内部の改行は対象外です。
    /// </summary>
    [Theory]
    [InlineData("class C { C(\n int x,\n int y) { } C Build() => new C(\n 1,\n 2); }")]
    [InlineData("class C { void M(\n int x,\n int y) { } string Label => nameof(\n M); }")]
    [InlineData("class C { int M(int x) => M(1 +\n 2); }")]
    [InlineData("class C { int M(System.Func<int, int> f) => (f)(\n 1); }")]
    [InlineData("// <auto-generated/>\nclass C { int M(int x) => M(\n 1); }")]
    [InlineData("class C { int M(int x) => M(\n 1, ); }")]
    public async Task RAW468_引数の折り返し以外は報告しない(string source)
    {
        Assert.Empty(await AnalyzeAsync(source));
    }

    /// <summary>
    /// 折り返しの基準値を設定します。
    /// </summary>
    private static string Settings(string value) =>
        $"<Project><RAW468InvocationWrapThreshold>{value}</RAW468InvocationWrapThreshold></Project>";

    /// <summary>
    /// 利用先のコンパイルにRAW468を適用します。
    /// </summary>
    private static Task<IReadOnlyCollection<Diagnostic>> AnalyzeAsync(string source, IReadOnlyDictionary<string, string>? files = null) =>
        AnalyzerTestHelper.AnalyzeAsync(source, new InvocationWrapAnalyzer(), "/repo/Report.cs", "App", files);
}
