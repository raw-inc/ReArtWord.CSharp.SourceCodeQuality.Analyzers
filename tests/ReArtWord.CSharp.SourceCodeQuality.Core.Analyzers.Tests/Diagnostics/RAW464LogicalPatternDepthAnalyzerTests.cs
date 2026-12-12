using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 論理パターンをまとめる括弧の深さと診断位置を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW464LogicalPatternDepthAnalyzerTests
{
    /// <summary>
    /// 式の中で初めて4層目に入る開き括弧だけを報告します。
    /// </summary>
    /// <param name="body">診断位置のマーカー付きのメソッド本体です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("=> n is not 0 and (10 or (20 or /*診断位置*/(30 or < 5)));")]
    [InlineData("=> n is 1 or (2 or (3 or /*診断位置*/(4 or (5 or 6))));")]
    [InlineData("=> n is 1 or (2 or (3 or /*診断位置*/(not (4 or 5))));")]
    [InlineData("=> n is >= 0 and (< 10 and (not 1 and /*診断位置*/(not 2 and not 3)));")]
    [InlineData("=> n switch { 1 or (2 or (3 or /*診断位置*/(4 or 5))) => true, _ => false };")]
    [InlineData("{ switch (n) { case 1 or (2 or (3 or /*診断位置*/(4 or 5))): return true; default: return false; } }")]
    [InlineData("=> this is { X: 1 or (2 or (3 or /*診断位置*/(4 or 5))) };")]
    public async Task RAW464_4層目の開き括弧に報告する(string body)
    {
        string source = DiagnosticLocationAssert.RemoveMarker(
            $"class Target {{ int X => 1; bool Test(int n) {body} }}", out int start);

        foreach (LanguageVersion version in new[] { LanguageVersion.CSharp9, LanguageVersion.Default })
        {
            ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
                source, version, new LogicalPatternDepthAnalyzer());

            Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(diagnostics).Severity);
            DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW464", source, start, "(");
        }
    }

    /// <summary>
    /// 左右に独立した4層目があれば、それぞれの位置に報告します。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW464_別の枝の違反はそれぞれ報告する()
    {
        const string source = "class Target { bool Test(int n) => n is 0 or (1 or (2 or (3 or 4)) or (5 or (6 or 7))); }";
        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, LanguageVersion.Default, new LogicalPatternDepthAnalyzer());

        Assert.Equal(2, diagnostics.Length);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW464", source, source.IndexOf("(3", StringComparison.Ordinal), "(");
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW464", source, source.IndexOf("(6", StringComparison.Ordinal), "(");
    }

    /// <summary>
    /// 条件の個数や、同じ深さに並ぶ括弧、パターン以外の括弧は数えません。
    /// </summary>
    /// <param name="body">許可するメソッド本体です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("=> n is 1 or 2 or 3 or 4 or 5;")]
    [InlineData("=> n is 1 or (2 or (3 or (4)));")]
    [InlineData("=> n is not 0 and (10 or (20 or < 5));")]
    [InlineData("=> n is not 0 and (10 or 20 or 30 or < 5);")]
    [InlineData("=> n is (1 or 2) or (3 or 4) or (5 or 6);")]
    [InlineData("{ if ((System.Math.Abs(n) is not 0 and (10 or (20 or < 5)))) { return true; } return false; }")]
    [InlineData("=> n switch { 1 or (2 or (3 or 4)) => true, 5 or (6 or (7 or 8)) => false, _ => true };")]
    [InlineData("=> this is { X: 1 or (2 or (3 or 4)), Y: 1 or (2 or (3 or 4)) };")]
    public async Task RAW464_3層以内では報告しない(string body)
    {
        string source = $"class Target {{ int X => 1; int Y => 2; bool Test(int n) {body} }}";

        Assert.Empty(await LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new LogicalPatternDepthAnalyzer()));
    }

    /// <summary>
    /// 利用先のテストも検査し、生成コードとCoreの自己テストは除外します。
    /// </summary>
    /// <param name="path">検査対象のファイルです。</param>
    /// <param name="assembly">アセンブリ名です。</param>
    /// <param name="expected">診断の有無です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("/repo/tests/Sample.cs", "App.Tests", true)]
    [InlineData("/repo/src/Sample.g.cs", "App", false)]
    [InlineData("/repo/tests/Sample.cs", "ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests", false)]
    public async Task RAW464_適用範囲を区別する(string path, string assembly, bool expected)
    {
        const string source = "class Sample { bool Test(int n) => n is 1 or (2 or (3 or (4 or 5))); }";
        IReadOnlyCollection<Diagnostic> diagnostics = await AnalyzerTestHelper.AnalyzeAsync(
            source, new LogicalPatternDepthAnalyzer(), path, assembly);

        if (expected)
        {
            Assert.Equal("RAW464", Assert.Single(diagnostics).Id);
        }
        else
        {
            Assert.Empty(diagnostics);
        }
    }
}
