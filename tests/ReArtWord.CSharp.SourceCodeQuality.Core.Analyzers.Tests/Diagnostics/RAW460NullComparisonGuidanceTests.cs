using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// null比較の演算子、型、言語バージョンに合う修正案を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW460NullComparisonGuidanceTests
{
    /// <summary>
    /// 診断で案内する比較式が、同じ言語バージョンと型でコンパイルできることを確認します。
    /// </summary>
    /// <param name="version">言語バージョンです。</param>
    /// <param name="signature">引数と制約を含むメソッド宣言です。</param>
    /// <param name="comparison">演算子の位置を示すマーカー付きの比較式です。</param>
    /// <param name="suggestion">案内する式です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData(LanguageVersion.CSharp6, "Check(object value)", "value /*診断位置*/== null", "object.ReferenceEquals(value, null)")]
    [InlineData(LanguageVersion.CSharp7_3, "Check(object value)", "value /*診断位置*/!= null", "!(value is null)")]
    [InlineData(LanguageVersion.CSharp7_3, "Check<T>(T value)", "value /*診断位置*/== null", "object.ReferenceEquals(value, null)")]
    [InlineData(LanguageVersion.CSharp7_3, "Check<T>(T value)", "null /*診断位置*/!= value", "!object.ReferenceEquals(value, null)")]
    [InlineData(LanguageVersion.CSharp7_3, "Check<T>(T value) where T : class", "null /*診断位置*/== value", "value is null")]
    [InlineData(LanguageVersion.CSharp7_3, "Check<T>(T value) where T : System.IDisposable", "value /*診断位置*/== null", "object.ReferenceEquals(value, null)")]
    [InlineData(LanguageVersion.CSharp8, "Check<T>(T value)", "null /*診断位置*/== value", "value is null")]
    [InlineData(LanguageVersion.CSharp8, "Check(object value)", "value /*診断位置*/!= null", "!(value is null)")]
    [InlineData(LanguageVersion.CSharp8, "Check(int? value)", "null /*診断位置*/!= value", "!(value is null)")]
    [InlineData(LanguageVersion.CSharp9, "Check<T>(T value)", "value /*診断位置*/!= null", "value is not null")]
    [InlineData(LanguageVersion.Default, "Check(object value)", "null /*診断位置*/!= value", "value is not null")]
    public async Task RAW460_使用できる比較式だけを案内する(
        LanguageVersion version, string signature, string comparison, string suggestion)
    {
        ArgumentNullException.ThrowIfNull(suggestion);
        string prefix = $"public class Target {{ public bool {signature} => ";
        string source = DiagnosticLocationAssert.RemoveMarker(prefix + comparison + "; }", out int start);
        NullAndStringComparisonAnalyzer analyzer = new();

        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(source, version, analyzer);

        Diagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW460", source, start, source.Substring(start, 2));
        string message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains(suggestion, message, StringComparison.Ordinal);
        if (version is not LanguageVersion.Default and < LanguageVersion.CSharp9)
        {
            Assert.DoesNotContain("is not null", message, StringComparison.Ordinal);
        }

        if (suggestion.Contains("ReferenceEquals", StringComparison.Ordinal))
        {
            Assert.DoesNotContain("is null", message, StringComparison.Ordinal);
        }

        Assert.Empty(await LanguageVersionTestHelper.AnalyzeAsync(prefix + suggestion + "; }", version, analyzer));
    }
}
