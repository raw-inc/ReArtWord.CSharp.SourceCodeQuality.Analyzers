using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 理由のない無効化条件について、ディレクティブの範囲と検出条件を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW322DirectiveLocationTests
{
    /// <summary>
    /// 行頭の余白、末尾のコメント、改行、無効な本体は含めず、条件の括弧までを示します。
    /// </summary>
    [Theory]
    [InlineData("#if FALSE", "\n", false)]
    [InlineData("#if false", "\r\n", false)]
    [InlineData("#if (FALSE)", "\r\n", false)]
    [InlineData("#if ((false))", "\n", true)]
    [InlineData("#  if   ( FALSE )", "\n", false)]
    public async Task RAW322_条件の末尾までを報告する(string directive, string newline, bool defined)
    {
        ArgumentNullException.ThrowIfNull(directive);
        string source = string.Join(newline, "class C", "{", "    " + directive + "   // 注記", "    int value;", "#endif", "}");
        var diagnostics = await AnalyzeAsync(source, defined);

        Diagnostic d = Assert.Single(diagnostics);
        int start = source.IndexOf('#', StringComparison.Ordinal);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW322", source, start, directive);
        Assert.Equal(new LinePositionSpan(new LinePosition(2, 4), new LinePosition(2, 4 + directive.Length)),
            d.Location.GetLineSpan().Span);
        Assert.Equal(DiagnosticSeverity.Error, d.Severity);
    }

    /// <summary>
    /// FALSE の定義や理由コメントの判定を維持します。
    /// </summary>
    [Theory]
    [InlineData("#if FALSE", true)]
    [InlineData("#if (FALSE)", true)]
    [InlineData("// TODO: 移行後に有効化する\n#if false", false)]
    [InlineData("/* FIXME: 動作確認後に戻す */\n#if FALSE", false)]
    public async Task RAW322_理由がある場合と定義済みのシンボルは除外する(string directive, bool defined)
    {
        Assert.Empty(await AnalyzeAsync(directive + "\nclass C { }\n#endif", defined));
    }

    /// <summary>
    /// 2つの条件を同じファイル内で別々に報告します。
    /// </summary>
    [Fact]
    public async Task RAW322_無効な本体と終了行を含めない()
    {
        const string source = "#if false\nclass C { }\n#endif\n#if (FALSE)\nclass D { }\n#endif";
        var diagnostics = await AnalyzeAsync(source, false);
        Assert.Equal(2, diagnostics.Count);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW322", source, 0, "#if false");
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW322", source, source.LastIndexOf("#if", StringComparison.Ordinal), "#if (FALSE)");
    }

    /// <summary>
    /// FALSE の定義有無を指定して解析します。
    /// </summary>
    private static Task<IReadOnlyCollection<Diagnostic>> AnalyzeAsync(string source, bool defined) =>
        AnalyzerTestHelper.AnalyzeAsync(source, new PreprocessorDirectiveGovernanceAnalyzer(),
            "/repo/src/Target.cs", "App", preprocessorSymbols: defined ? ["FALSE"] : []);
}
