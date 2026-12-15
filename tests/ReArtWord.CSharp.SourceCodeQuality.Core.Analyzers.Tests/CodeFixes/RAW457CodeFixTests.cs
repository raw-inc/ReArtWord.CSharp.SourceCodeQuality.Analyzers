using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 連続スペースの修正範囲と一括適用の結果を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW457CodeFixTests
{
    /// <summary>
    /// 字下げや文字列・コメントを残し、同じ行の複数の空白を1回で直します。
    /// </summary>
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task RAW457_トークン間の空白だけを整える(string newline)
    {
        using CodeFixTest test = new(new TokenSpacingCodeFixProvider(), new OperatorSeparatorSpacingAnalyzer());
        string before = "class C" + newline + "{" + newline + "    string  s    = \"a  b\"; //  保持" + newline + "}";
        string after = "class C" + newline + "{" + newline + "    string s = \"a  b\"; //  保持" + newline + "}";
        await test.VerifyAsync(test.Create(before), after);
    }

    /// <summary>
    /// 重複した診断やカンマの前後で空白を二重に編集しません。
    /// </summary>
    [Fact]
    public async Task RAW457_カンマ直前の空白は残さない()
    {
        using CodeFixTest test = new(new TokenSpacingCodeFixProvider(), new OperatorSeparatorSpacingAnalyzer());
        Document document = test.Create("class C { int[] a = { 1    ,  2 }; }");
        var diagnostics = await test.AnalyzeAsync(document);
        var spaces = diagnostics.Where(static d => d.Id == "RAW457").ToArray();
        Assert.Equal(2, spaces.Length);
        Assert.Contains(diagnostics, static d => d.Id == "RAW459");
        Document after = await test.ApplyAllAsync(document, [spaces[1], spaces[0], spaces[0]]);
        Assert.Equal("class C { int[] a = { 1, 2 }; }", (await after.GetTextAsync()).ToString());
        Assert.Empty(await test.AnalyzeAsync(after));
    }

    /// <summary>
    /// 無効な領域や生成コード、ファイル別の無効設定には修正の起点となる診断がありません。
    /// </summary>
    [Theory]
    [InlineData("class C { string s = \"a  b\"; /*  例 */ }", "Target.cs")]
    [InlineData("#if false\nclass  C { }\n#endif", "Target.cs")]
    [InlineData("class  C { }", "Sample.g.cs")]
    [InlineData("class  C { }", "Disabled.cs")]
    public async Task RAW457_対象外の箇所を変更しない(string source, string file)
    {
        using CodeFixTest test = new(new TokenSpacingCodeFixProvider(), new OperatorSeparatorSpacingAnalyzer());
        Document document = test.Create(source, config: "[Disabled.cs]\ndotnet_diagnostic.RAW457.severity = none", file: file);
        Assert.Empty(await test.AnalyzeAsync(document));
    }

    /// <summary>
    /// 単純なスペース以外も含む区間では診断があっても修正を提示しません。
    /// </summary>
    [Fact]
    public async Task RAW457_全角スペースを削らない()
    {
        using CodeFixTest test = new(new TokenSpacingCodeFixProvider(), new OperatorSeparatorSpacingAnalyzer());
        Document document = test.Create("class  \u3000C { }");
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document));
        Assert.Empty(await test.ActionsAsync(document, diagnostic));
    }
}
