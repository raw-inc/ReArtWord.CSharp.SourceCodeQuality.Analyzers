using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 補間式の改行可否に応じた三項演算子の検査を確認します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW456InterpolatedStringTests
{
    /// <summary>
    /// 通常の補間文字列では、補間式内で改行できるC# 11から整列を求めます。
    /// </summary>
    /// <param name="version">言語バージョンです。</param>
    /// <param name="expected">診断の有無です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData(LanguageVersion.CSharp7_3, false)]
    [InlineData(LanguageVersion.CSharp8, false)]
    [InlineData(LanguageVersion.CSharp9, false)]
    [InlineData(LanguageVersion.CSharp10, false)]
    [InlineData(LanguageVersion.CSharp11, true)]
    [InlineData(LanguageVersion.Default, true)]
    public async Task RAW456_通常の補間文字列では言語バージョンで検査を切り替える(
        LanguageVersion version, bool expected)
    {
        string source = DiagnosticLocationAssert.RemoveMarker(
            """class Target { string Format(bool ok) => $"{(ok /*診断位置*/? 1 : 0)}"; }""", out int start);

        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, version, new TernaryExpressionStyleAnalyzer());

        if (!expected)
        {
            Assert.Empty(diagnostics);
            return;
        }

        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(diagnostics).Severity);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW456", source, start, "?");
    }

    /// <summary>
    /// 逐語的な補間文字列内と補間の外では、C# 10以前でも書式を検査します。
    /// </summary>
    /// <param name="expression">検査対象の式です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("""$@"{(ok /*診断位置*/? 1 : 0)}" """)]
    [InlineData("""@$"{(ok /*診断位置*/? 1 : 0)}" """)]
    [InlineData("""ok /*診断位置*/? $"{1}" : $"{2}" """)]
    [InlineData("""ok /*診断位置*/? $"{(ok ? 1 : 0)}" : "no" """)]
    public async Task RAW456_改行可能な箇所は検査する(string expression)
    {
        string source = DiagnosticLocationAssert.RemoveMarker(
            $"class Target {{ string Format(bool ok) => {expression}; }}", out int start);

        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, LanguageVersion.CSharp10, new TernaryExpressionStyleAnalyzer());

        Assert.Single(diagnostics);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW456", source, start, "?");
    }

    /// <summary>
    /// 改行可能な補間式で、疑問符に揃えたコロンを許可します。
    /// </summary>
    /// <param name="version">言語バージョンです。</param>
    /// <param name="prefix">補間文字列の開始記号です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData(LanguageVersion.CSharp10, "$@")]
    [InlineData(LanguageVersion.CSharp11, "$")]
    public async Task RAW456_整列済みの補間式は検出しない(LanguageVersion version, string prefix)
    {
        string first = "class Target { string Format(bool ok) => " + prefix + "\"{(ok ? 1";
        string source = first + "\n" + new string(' ', first.IndexOf('?', StringComparison.Ordinal)) + ": 0)}\"; }";

        Assert.Empty(await LanguageVersionTestHelper.AnalyzeAsync(source, version, new TernaryExpressionStyleAnalyzer()));
    }

    /// <summary>
    /// 書式検査を除外しても、補間式内の条件数は集計します。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW455_改行できない補間式も条件数を検査する()
    {
        const string source = """
            class Target
            {
                string Format(bool ok) => $"{(ok ? 1 : ok ? 2 : ok ? 3 : ok ? 4 : ok ? 5 : 0)}";
            }
            """;

        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, LanguageVersion.CSharp10, new TernaryExpressionStyleAnalyzer());

        Assert.Equal("RAW455", Assert.Single(diagnostics).Id);
    }
}
