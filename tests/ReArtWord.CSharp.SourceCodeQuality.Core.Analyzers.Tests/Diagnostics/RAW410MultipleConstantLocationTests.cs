using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 複数の定数の宣言では、診断文と同じ名前の識別子を示すことを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW410MultipleConstantLocationTests
{
    /// <summary>
    /// 同一行や別の行に宣言した各定数の識別子に、対応する診断を1件だけ報告します。
    /// </summary>
    [Theory]
    [InlineData(false, " ")]
    [InlineData(false, "\r\n    ")]
    [InlineData(true, " ")]
    [InlineData(true, "\n        ")]
    public async Task RAW410_変数名ごとに別の位置へ報告する(bool local, string separator)
    {
        string declaration = "const int First = 1," + separator + "@class = 2," + separator + "Last = 3;";
        string source = Wrap(declaration, local);
        var diagnostics = await AnalyzeAsync(source);
        Assert.Equal(3, diagnostics.Length);
        foreach (string name in new[] { "First", "@class", "Last" })
        {
            TextSpan span = new(source.IndexOf(name, StringComparison.Ordinal), name.Length);
            Diagnostic d = Assert.Single(diagnostics, item => item.Location.SourceSpan == span);
            Assert.Equal("RAW410", d.Id);
            Assert.Equal(DiagnosticSeverity.Warning, d.Severity);
            Assert.Equal(SourceText.From(source).Lines.GetLinePositionSpan(span), d.Location.GetLineSpan().Span);
            string message = d.GetMessage(CultureInfo.InvariantCulture);
            Assert.Contains($"'{name}'", message, StringComparison.Ordinal);
            Assert.Contains(local ? "ローカル変数" : "readonly", message, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// 単独宣言では従来どおり const キーワードに報告します。
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RAW410_単独の定数はキーワードに報告する(bool local)
    {
        string source = Wrap("const int Value = 1;", local);
        var diagnostics = await AnalyzeAsync(source);
        Assert.Single(diagnostics);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW410", source, source.IndexOf("const", StringComparison.Ordinal), "const");
    }

    /// <summary>
    /// 宣言をメソッド内またはクラス直下に配置します。
    /// </summary>
    private static string Wrap(string declaration, bool local) =>
        local ? "class C { void M() { " + declaration + " } }" : "class C { " + declaration + " }";

    /// <summary>
    /// 対象コードをコンパイルし、定数宣言を解析します。
    /// </summary>
    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source) =>
        LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new ConstAndAwaitAnalyzer());
}
