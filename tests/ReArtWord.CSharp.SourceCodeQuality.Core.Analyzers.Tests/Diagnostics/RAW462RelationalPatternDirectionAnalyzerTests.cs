using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 関係パターン内の比較方向と演算子の診断位置を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW462RelationalPatternDirectionAnalyzerTests
{
    /// <summary>
    /// 各構文で比較方向が逆の演算子だけを報告します。
    /// </summary>
    /// <param name="expression">マーカー付きの式です。</param>
    /// <param name="token">診断対象の演算子です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("n is /*診断位置*/> 20", ">")]
    [InlineData("n is /*診断位置*/>= 20 and < 80", ">=")]
    [InlineData("n is < 20 or (/*診断位置*/>= 80)", ">=")]
    [InlineData("n is not (/*診断位置*/> 20)", ">")]
    [InlineData("n switch { /*診断位置*/>= 1 => true, _ => false }", ">=")]
    [InlineData("this is { Count: /*診断位置*/> 0 }", ">")]
    public async Task RAW462_比較演算子へ報告する(string expression, string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        string source = DiagnosticLocationAssert.RemoveMarker(
            $"class Target {{ int Count => 1; bool Test(int n) => {expression}; }}", out int start);

        foreach (LanguageVersion version in new[] { LanguageVersion.CSharp9, LanguageVersion.Default })
        {
            ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
                source, version, new RelationalPatternDirectionAnalyzer());

            Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(diagnostics).Severity);
            DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW462", source, start, token);
        }
    }

    /// <summary>
    /// switch文の複数の関係パターンをそれぞれ1回だけ報告します。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW462_caseごとに演算子を検出する()
    {
        const string source = """
            class Target
            {
                int Test(int n)
                {
                    switch (n)
                    {
                        case > 80: return 2;
                        case >= 20: return 1;
                        default: return 0;
                    }
                }
            }
            """;

        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, LanguageVersion.CSharp9, new RelationalPatternDirectionAnalyzer());

        Assert.Equal(2, diagnostics.Length);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW462", source, source.IndexOf('>', StringComparison.Ordinal), ">");
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW462", source, source.LastIndexOf('>'), ">=");
    }

    /// <summary>
    /// 二項比較はRAW451に任せ、定数パターンや左側が小さい比較は報告しません。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW462_通常の二項比較と許可するパターンは対象外()
    {
        const string source = """
            class Target
            {
                bool Test(int n) => n > 0 || n >= 3 || n is < 1 or 2 or 3 || n is <= 80 || (20 <= n && n < 80);
            }
            """;
        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, LanguageVersion.Default, new RelationalPatternDirectionAnalyzer());

        Assert.Empty(diagnostics);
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
    public async Task RAW462_適用範囲を区別する(string path, string assembly, bool expected)
    {
        const string source = "class Sample { bool Test(int n) => n is > 10; }";
        IReadOnlyCollection<Diagnostic> diagnostics = await AnalyzerTestHelper.AnalyzeAsync(
            source, new RelationalPatternDirectionAnalyzer(), path, assembly);

        if (expected)
        {
            Assert.Equal("RAW462", Assert.Single(diagnostics).Id);
        }
        else
        {
            Assert.Empty(diagnostics);
        }
    }
}
