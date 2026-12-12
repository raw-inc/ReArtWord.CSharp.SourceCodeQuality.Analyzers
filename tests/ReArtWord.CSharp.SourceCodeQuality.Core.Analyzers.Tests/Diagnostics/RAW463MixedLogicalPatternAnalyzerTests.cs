using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// andとorが混在する論理パターンで括弧が必要な範囲を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW463MixedLogicalPatternAnalyzerTests
{
    /// <summary>
    /// orの選択肢のうち、括弧を省略したandのまとまりだけを報告します。
    /// </summary>
    /// <param name="expression">診断位置を示すマーカー付きパターンです。</param>
    /// <param name="group">括弧で囲む範囲です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("n is 99 or /*診断位置*/>= 10 and < 20", ">= 10 and < 20")]
    [InlineData("n is /*診断位置*/not 0 and < 20 or 99", "not 0 and < 20")]
    [InlineData("n is /*診断位置*/>= 1 and < 9 and not 4 or 10", ">= 1 and < 9 and not 4")]
    [InlineData("n is (>= 0 and < 2) or /*診断位置*/>= 4 and < 8", ">= 4 and < 8")]
    [InlineData("n is (99 or /*診断位置*/>= 10 and < 20)", ">= 10 and < 20")]
    [InlineData("n is not (99 or /*診断位置*/>= 10 and < 20)", ">= 10 and < 20")]
    [InlineData("this is { X: 99 or /*診断位置*/>= 10 and < 20 }", ">= 10 and < 20")]
    public async Task RAW463_括弧が必要な範囲を報告する(string expression, string group)
    {
        ArgumentNullException.ThrowIfNull(group);
        string source = DiagnosticLocationAssert.RemoveMarker(
            $"class Target {{ int X => 1; bool Test(int n) => {expression}; }}",
            out int start);

        foreach (LanguageVersion version in new[] { LanguageVersion.CSharp9, LanguageVersion.Default })
        {
            ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
                source, version, new MixedLogicalPatternAnalyzer());

            Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(diagnostics).Severity);
            DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW463", source, start, group);
        }
    }

    /// <summary>
    /// switch文と式でorの左右にあるandを別々に検査します。
    /// </summary>
    /// <param name="body">メソッド本体です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("=> n switch { >= 1 and < 4 or >= 6 and < 9 => true, _ => false };")]
    [InlineData("{ switch (n) { case >= 1 and < 4 or >= 6 and < 9: return true; default: return false; } }")]
    public async Task RAW463_orの両側に括弧が必要なら2件報告する(string body)
    {
        string source = $"class Target {{ bool Test(int n) {body} }}";
        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, LanguageVersion.CSharp9, new MixedLogicalPatternAnalyzer());

        Assert.Equal(2, diagnostics.Length);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW463", source, source.IndexOf(">=", StringComparison.Ordinal), ">= 1 and < 4");
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW463", source, source.LastIndexOf(">=", StringComparison.Ordinal), ">= 6 and < 9");
    }

    /// <summary>
    /// 括弧で区別された条件や独立したパターンを混同しません。
    /// </summary>
    /// <param name="expression">許可する式です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("n is 99 or (>= 10 and < 20)")]
    [InlineData("n is (99 or >= 10) and < 20")]
    [InlineData("n is (>= 1 and < 4) or (>= 6 and < 9)")]
    [InlineData("n is 1 or 2 or 3")]
    [InlineData("n is >= 0 and < 10 and not 5")]
    [InlineData("n is not 0 and (10 or (20 or < 5))")]
    [InlineData("n is 1 or 2 || n is >= 10 and < 20 && n != 12")]
    [InlineData("this is { X: 1 or 2, Y: >= 1 and < 5 }")]
    [InlineData("n switch { 1 or 2 => true, >= 4 and < 8 => false, _ => true }")]
    public async Task RAW463_条件のまとまりが明確なら報告しない(string expression)
    {
        string source = $"class Target {{ int X => 1; int Y => 2; bool Test(int n) => {expression}; }}";

        Assert.Empty(await LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new MixedLogicalPatternAnalyzer()));
    }

    /// <summary>
    /// 利用先のテストも検査し、生成コードとCoreの自己テストは除外します。
    /// </summary>
    /// <param name="path">検査対象のファイルです。</param>
    /// <param name="assembly">アセンブリ名です。</param>
    /// <param name="expected">診断の有無です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("n is /repo/tests/Sample.cs", "App.Tests", true)]
    [InlineData("n is /repo/src/Sample.g.cs", "App", false)]
    [InlineData("n is /repo/tests/Sample.cs", "ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests", false)]
    public async Task RAW463_適用範囲を区別する(string path, string assembly, bool expected)
    {
        const string source = "class Sample { bool Test(int n) => n is 0 or >= 10 and < 20; }";
        IReadOnlyCollection<Diagnostic> diagnostics = await AnalyzerTestHelper.AnalyzeAsync(
            source, new MixedLogicalPatternAnalyzer(), path, assembly);

        if (expected)
        {
            Assert.Equal("RAW463", Assert.Single(diagnostics).Id);
        }
        else
        {
            Assert.Empty(diagnostics);
        }
    }
}
