using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 最後の引数の形と、外側の初期化子の直前にある空白の診断範囲を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW467OuterInitializerAnalyzerTests
{
    private const string Prefix = "class Frame { public Frame(object item) { } public int Size; Frame Make() => ";
    private const string Inner = "new Frame(new Frame(null)\n{\n    Size = 2\n}";
    private const string Outer = "{ Size = 3 }; }";

    /// <summary>
    /// 利用先のテストも含め、閉じ丸括弧の直後から開き波括弧の直前までを1件で示します。
    /// </summary>
    [Theory]
    [InlineData(" ", "/repo/src/Target.cs", "Sample")]
    [InlineData("\t", "/repo/tests/Target.cs", "Sample")]
    [InlineData(" \r\n    \r\n\t\r\n  ", "/repo/Target.cs", "Sample.Tests")]
    [InlineData("\n    ", "/repo/tests/Target.cs", "Sample.Tests")]
    public async Task RAW467_空白と改行をまとめて報告する(string gap, string file, string assembly)
    {
        ArgumentNullException.ThrowIfNull(gap);
        const string before = Prefix + Inner + ")";
        var diagnostics = await AnalyzerTestHelper.AnalyzeAsync(
            before + gap + Outer, new OuterInitializerAnalyzer(), file, assembly);
        Diagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal("RAW467", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("可読性", diagnostic.Descriptor.Category);
        Assert.Equal("外側の初期化子の「{」は「)」の直後に置いてください。", diagnostic.GetMessage(CultureInfo.InvariantCulture));
        Assert.Equal(new TextSpan(before.Length, gap.Length), diagnostic.Location.SourceSpan);
    }

    /// <summary>
    /// 最後の引数の閉じ波括弧と同じ行に閉じ丸括弧がない場合や、コメントなどが挟まる場合は除外します。
    /// </summary>
    [Theory]
    [InlineData("){ Size = 3 }; }")]
    [InlineData("\n)\n" + Outer)]
    [InlineData(" /* 注記 */ ) " + Outer)]
    [InlineData(") /* 注記 */ " + Outer)]
    [InlineData(") // 注記\n" + Outer)]
    [InlineData(")\n#pragma warning disable CS0168\n" + Outer)]
    [InlineData(")\n#if false\nignored\n#endif\n" + Outer)]
    [InlineData("); }")]
    [InlineData(" " + Outer)]
    [InlineData(") { Size = 3")]
    [InlineData(") { Size = }; }")]
    public async Task RAW467_連結できない境界や不完全な構文は報告しない(string suffix)
    {
        var diagnostics = await AnalyzerTestHelper.AnalyzeAsync(
            Prefix + Inner + suffix, new OuterInitializerAnalyzer(), "/repo/Target.cs", "Sample");
        Assert.Empty(diagnostics);
    }

    /// <summary>
    /// 生成コード、ビルド中間出力、Core自身の解析テストを除外します。
    /// </summary>
    [Theory]
    [InlineData("/repo/Target.g.cs", "Sample")]
    [InlineData("/repo/obj/Target.cs", "Sample.Tests")]
    [InlineData("/repo/tests/Target.cs", "ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests")]
    [InlineData("/repo/tests/ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests/Target.cs", "Sample")]
    public async Task RAW467_検査対象外のファイルでは報告しない(string file, string assembly)
    {
        var diagnostics = await AnalyzerTestHelper.AnalyzeAsync(
            Prefix + Inner + ")\n" + Outer, new OuterInitializerAnalyzer(), file, assembly);
        Assert.Empty(diagnostics);
    }
}
