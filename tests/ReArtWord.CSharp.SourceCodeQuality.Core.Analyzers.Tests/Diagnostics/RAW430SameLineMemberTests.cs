using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 同じ行にある複数のメンバー境界を別々に示すことを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW430SameLineMemberTests
{
    /// <summary>
    /// 同じ行の2つの境界に、それぞれ1件の挿入位置を報告します。
    /// </summary>
    [Fact]
    public async Task RAW430_同一行の各メンバーの直前を示す()
    {
        const string source = "class C { void A() { } void B() { } void D() { } }";
        var diagnostics = await AnalyzeAsync(source);
        Assert.Equal(2, diagnostics.Count);
        foreach (string next in new[] { "void B", "void D" })
        {
            VerifyPosition(diagnostics, source, source.IndexOf(next, StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// 属性を含む宣言、コンストラクター、初期化子付きのプロパティでも宣言の途中を指しません。
    /// </summary>
    [Theory]
    [InlineData("C() { } /*診断位置*/[System.Obsolete] void B() { }")]
    [InlineData("void A() { }/*診断位置*/void B() { }")]
    [InlineData("int P { get; } = 1; /*診断位置*/void B() { }")]
    [InlineData("int P { get; } =\n    1; /*診断位置*/void B() { }")]
    [InlineData("int P { get; } =\n\n    1; /*診断位置*/void B() { }")]
    [InlineData("void A() { }\r\n/*診断位置*/    // 説明\r\n    void B() { }")]
    [InlineData("void A() { }\n\n/*診断位置*/\n    void B() { }")]
    public async Task RAW430_メンバーの末尾と次の宣言から位置を決める(string members)
    {
        string source = DiagnosticLocationAssert.RemoveMarker("class C { " + members + " }", out int start);
        var diagnostics = await AnalyzeAsync(source);
        Assert.Single(diagnostics);
        VerifyPosition(diagnostics, source, start);
    }

    /// <summary>
    /// ファイルの絶対位置と行・列の両方を検証します。
    /// </summary>
    private static void VerifyPosition(IReadOnlyCollection<Diagnostic> diagnostics, string source, int position)
    {
        Diagnostic d = Assert.Single(diagnostics, item => item.Location.SourceSpan.Start == position);
        Assert.Equal("RAW430", d.Id);
        Assert.Equal(new TextSpan(position, 0), d.Location.SourceSpan);
        Assert.Equal(SourceText.From(source).Lines.GetLinePosition(position), d.Location.GetLineSpan().StartLinePosition);
    }

    /// <summary>
    /// メンバー間の空行を解析します。
    /// </summary>
    private static Task<IReadOnlyCollection<Diagnostic>> AnalyzeAsync(string source) =>
        AnalyzerTestHelper.AnalyzeAsync(source, new MemberSpacingAnalyzer(), "/repo/src/C.cs", "App");
}
