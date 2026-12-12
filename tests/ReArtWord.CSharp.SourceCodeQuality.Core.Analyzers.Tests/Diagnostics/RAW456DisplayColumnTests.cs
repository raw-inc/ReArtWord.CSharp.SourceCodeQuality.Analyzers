using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 三項演算子の表示幅と、ソース上で報告する位置を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW456DisplayColumnTests
{
    /// <summary>
    /// 全角文字の幅を合計してから1回だけ切り上げ、前後1桁のずれを検出します。
    /// </summary>
    /// <param name="text">条件に含める文字列です。</param>
    /// <param name="width">全角1文字の幅です。</param>
    /// <param name="spaces">正しいコロンの前のスペース数です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("A", null, 28)]
    [InlineData("ｱ", null, 28)]
    [InlineData("あ", null, 29)]
    [InlineData("１", null, 29)]
    [InlineData("成否", null, 31)]
    [InlineData("成否", "1", 29)]
    [InlineData("あ", "1.5", 29)]
    [InlineData("成否", "1.5", 30)]
    [InlineData("日本語", "1.5", 32)]
    [InlineData("Ａb漢", "1.5", 31)]
    [InlineData("𠮷", "1", 28)]
    [InlineData("𠮷あ", "1.5", 30)]
    public async Task RAW456_全角幅を合計した表示桁を比較する(string text, string? width, int spaces)
    {
        Dictionary<string, string> files = new();
        if (width is not null)
        {
            files["/repo/App.csproj"] = Settings(width);
        }

        foreach (int offset in new[] { -1, 0, 1 })
        {
            string source = DiagnosticLocationAssert.RemoveMarker(
                "class Target\n{\n    int Test(string value)\n    {\n" +
                $"        return value == \"{text}\" ? 1\n" +
                new string(' ', spaces + offset) + "/*診断位置*/: 0;\n    }\n}", out int start);
            IReadOnlyCollection<Diagnostic> diagnostics = await AnalyzeAsync(source, files);

            if (offset == 0)
            {
                Assert.Empty(diagnostics);
            }
            else
            {
                Assert.Equal(DiagnosticSeverity.Error, Assert.Single(diagnostics).Severity);
                DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW456", source, start, ":");
            }
        }
    }

    /// <summary>
    /// 入れ子では対応する記号の直前までを個別に測ります。
    /// </summary>
    /// <param name="newline">改行コードです。</param>
    /// <param name="width">全角1文字の幅です。</param>
    /// <param name="spaces">内側の最初のコロンの前のスペース数です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("\n", "2", 16)]
    [InlineData("\r\n", "2", 16)]
    [InlineData("\n", "1.5", 15)]
    [InlineData("\r\n", "1.5", 15)]
    public async Task RAW456_入れ子の各組を独立して整列する(string newline, string width, int spaces)
    {
        string source = string.Join(newline,
            "class Target { int Test(bool a, bool 成否, bool dd, int c, int e, int f, int g) { int xx;",
            "  xx = a ? 成否 ? c",
            new string(' ', spaces) + ": dd ? e",
            new string(' ', spaces + 5) + ": f",
            "         : g;",
            "  return xx; } }");
        Dictionary<string, string> files = new() { ["/repo/App.csproj"] = Settings(width) };

        Assert.Empty(await AnalyzeAsync(source, files));
    }

    /// <summary>
    /// 小数点がカンマの環境でも、プロジェクト、共通設定、既定値の順に有効な幅を選びます。
    /// </summary>
    /// <param name="project">プロジェクトの設定です。</param>
    /// <param name="props">共通の設定です。</param>
    /// <param name="spaces">コロンの前のスペース数です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("1.5", "1", 30)]
    [InlineData("1", "1.5", 29)]
    [InlineData("0", "1.5", 30)]
    [InlineData("-1", "1.5", 30)]
    [InlineData("", "1.5", 30)]
    [InlineData("1,5", "1", 29)]
    [InlineData("invalid", "1.5", 30)]
    [InlineData("invalid", "0", 31)]
    [InlineData("<!-- 1 -->", "1.5", 30)]
    public async Task RAW456_小数の書式と優先順を守る(string project, string props, int spaces)
    {
        string source = "class T { int Test(string value) {\n        return value == \"成否\" ? 1\n"
            + new string(' ', spaces) + ": 0; } }";
        Dictionary<string, string> files = new()
        {
            ["/repo/App.csproj"] = Settings(project),
            ["/repo/Directory.Build.props"] = Settings(props),
        };

        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Assert.Empty(await AnalyzeAsync(source, files));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    /// <summary>
    /// 条件数の小数指定は無効なまま、コメント内の幅を無視します。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW456_他の数値設定の型を変えずコメントを無視する()
    {
        const string source = """
            class T { int Test(char code) {
                    return code == 'あ' ? 1
                                        : 0; } }
            """;
        Dictionary<string, string> files = new()
        {
            ["/repo/App.csproj"] = """
                <Project><PropertyGroup>
                  <!-- <RAW456FullWidthCharacterWidth>1</RAW456FullWidthCharacterWidth> -->
                  <RAW455TernaryConditionCountThreshold>0.5</RAW455TernaryConditionCountThreshold>
                </PropertyGroup></Project>
                """,
        };
        Assert.Empty(await AnalyzeAsync(source, files));
    }

    /// <summary>
    /// 幅を指定した設定ファイルを作成します。
    /// </summary>
    /// <param name="value">設定値です。</param>
    /// <returns>設定のXMLです。</returns>
    private static string Settings(string value)
    {
        return $"<Project><PropertyGroup><RAW456FullWidthCharacterWidth>{value}</RAW456FullWidthCharacterWidth></PropertyGroup></Project>";
    }

    /// <summary>
    /// 指定したファイルを適用して三項演算子を検査します。
    /// </summary>
    /// <param name="source">検査するソースです。</param>
    /// <param name="files">設定ファイルです。</param>
    /// <returns>報告された診断です。</returns>
    private static Task<IReadOnlyCollection<Diagnostic>> AnalyzeAsync(string source, IReadOnlyDictionary<string, string> files)
    {
        return AnalyzerTestHelper.AnalyzeAsync(source, new TernaryExpressionStyleAnalyzer(), "/repo/Target.cs", "App", files);
    }
}
