using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// カンマの両側が不正でも1か所に1件だけ報告することを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW459CommaDiagnosticTests
{
    /// <summary>
    /// 片側・両側の違反を同じカンマに報告します。隣のコメントや改行は変更対象に含めません。
    /// </summary>
    [Theory]
    [InlineData("1 ,2")]
    [InlineData("1 ,  2")]
    [InlineData("1 , 2")]
    [InlineData("1,2")]
    [InlineData("1,  2")]
    [InlineData("1 ,\r\n        2")]
    [InlineData("1 /* 説明 */,2")]
    [InlineData("1 ,/* 説明 */ 2")]
    public async Task RAW459_片側と両側の違反はいずれも一件になる(string values)
    {
        string source = Wrap("F(" + values + ");");
        var diagnostics = await AnalyzeAsync(source);
        Diagnostic d = Assert.Single(diagnostics, static d => d.Id == "RAW459");
        Assert.Equal(DiagnosticSeverity.Error, d.Severity);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW459", source, source.LastIndexOf(','), ",");
    }

    /// <summary>
    /// 1文内で隣り合う別々のカンマをまとめず、各位置を区別します。
    /// </summary>
    [Fact]
    public async Task RAW459_別々のカンマに一件ずつ報告する()
    {
        const string source = "class C { int[] values = { 1 ,2 ,3 }; }";
        var diagnostics = await AnalyzeAsync(source);
        Assert.Equal(2, diagnostics.Length);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW459", source, source.IndexOf(',', StringComparison.Ordinal), ",");
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW459", source, source.LastIndexOf(','), ",");
    }

    /// <summary>
    /// 改行、末尾カンマ、配列ランクやコメントの内部は違反にしません。
    /// </summary>
    [Theory]
    [InlineData("F(1,\n        2);")]
    [InlineData("F(1, /* 説明 */ 2);")]
    [InlineData("int[] a = { 1, 2, };")]
    [InlineData("int[,,] a = new int[1, 2, 3];")]
    [InlineData("string s = $\"{1,3}\";")]
    public async Task RAW459_区切り以外と正しい書き方は報告しない(string body)
    {
        Assert.Empty(await AnalyzeAsync(Wrap(body)));
    }

    /// <summary>
    /// 連続スペースを指す RAW457 はカンマの規則と個別に無効にできます。
    /// </summary>
    [Theory]
    [InlineData(null, 2, 1)]
    [InlineData("RAW457", 2, 0)]
    [InlineData("RAW459", 0, 1)]
    public async Task RAW459_同じカンマの重複だけを除く(string? disabled, int commas, int spaces)
    {
        string source = Wrap("F(1 ,2);\nF(1 ,  2);");
        CSharpCompilationOptions options = new(OutputKind.DynamicallyLinkedLibrary);
        if (disabled is not null)
        {
            options = options.WithSpecificDiagnosticOptions(
                ImmutableDictionary<string, ReportDiagnostic>.Empty.Add(disabled, ReportDiagnostic.Suppress));
        }

        CSharpCompilation compilation = CSharpCompilation.Create(
            "App", [CSharpSyntaxTree.ParseText(source)], [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)], options);
        Assert.Empty(compilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error));
        var diagnostics = await compilation.WithAnalyzers([new OperatorSeparatorSpacingAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        Assert.Equal(commas + spaces, diagnostics.Length);
        Assert.Equal(commas, diagnostics.Count(static d => d.Id == "RAW459"));
        Assert.Equal(spaces, diagnostics.Count(static d => d.Id == "RAW457"));
        if (commas != 0)
        {
            DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW459", source, source.IndexOf(",2", StringComparison.Ordinal), ",");
            DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW459", source, source.LastIndexOf(','), ",");
        }
    }

    /// <summary>
    /// 呼び出し先を含む検査用コードを用意します。
    /// </summary>
    private static string Wrap(string body) => "class C { void F(int a, int b) { } void M() { " + body + " } }";

    /// <summary>
    /// 区切り記号に関する診断を取得します。
    /// </summary>
    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source) =>
        LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new OperatorSeparatorSpacingAnalyzer());
}
