using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// switch式を案内する言語バージョンの境界を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW450SwitchGuidanceTests
{
    /// <summary>
    /// C# 8未満ではswitch文だけを案内します。
    /// </summary>
    /// <param name="version">言語バージョンです。</param>
    /// <param name="expectExpression">switch式を案内するかどうかです。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData(LanguageVersion.CSharp7_3, false)]
    [InlineData(LanguageVersion.CSharp8, true)]
    [InlineData(LanguageVersion.Default, true)]
    public async Task RAW450_言語に応じてswitch式を案内する(LanguageVersion version, bool expectExpression)
    {
        string source = DiagnosticLocationAssert.RemoveMarker("""
            public class Target
            {
                public int Choose(int n)
                {
                    /*診断位置*/if (n == 0) { return 1; }
                    else if (n == 1) { return 2; }
                    else if (n == 2) { return 3; }
                    else if (n == 3) { return 4; }
                    return 0;
                }
            }
            """, out int start);

        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, version, new ControlFlowStyleAnalyzer());

        Diagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW450", source, start, "if");
        string message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("switch 文", message, StringComparison.Ordinal);
        Assert.Equal(expectExpression, message.Contains("switch 式", StringComparison.Ordinal));
    }
}
