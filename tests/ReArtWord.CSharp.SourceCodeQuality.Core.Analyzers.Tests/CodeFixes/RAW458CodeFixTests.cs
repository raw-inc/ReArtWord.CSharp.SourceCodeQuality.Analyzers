using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 演算子とカンマの境界ごとに空白数を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW458CodeFixTests
{
    /// <summary>
    /// 個別修正と一括修正の結果を文書全体で比較します。
    /// </summary>
    [Theory]
    [InlineData("int M(int x,int y)=>x+-y;", "int M(int x, int y) => x + -y;")]
    [InlineData("int M() { int n=1+2; n+=3; return n; }", "int M() { int n = 1 + 2; n += 3; return n; }")]
    [InlineData("System.Func<int,int> f=x=>x*2;", "System.Func<int, int> f = x => x * 2;")]
    [InlineData("bool M(object o)=>o is(int);", "bool M(object o) => o is (int);")]
    [InlineData("int[] a = { 1 ,2,  3,};", "int[] a = { 1, 2, 3,};")]
    [InlineData("int[] a = { 1 ,\r\n    2,/* keep */3 };", "int[] a = { 1,\r\n    2,/* keep */3 };")]
    [InlineData("int n=/* keep */1+\n    2;", "int n =/* keep */1 +\n    2;")]
    [InlineData("string text=\"1 ,2\" + \" //  \";", "string text = \"1 ,2\" + \" //  \";")]
    public async Task RAW458_修正範囲と再解析結果を確認する(string source, string expected)
    {
        using CodeFixTest test = new(new TokenSpacingCodeFixProvider(), new OperatorSeparatorSpacingAnalyzer());
        await test.VerifyAsync(test.Create("class C { " + source + " }"), "class C { " + expected + " }");
    }

    /// <summary>
    /// 検査対象外のコードには修正の起点となる診断がありません。
    /// </summary>
    [Theory]
    [InlineData("int[,] a;")]
    [InlineData("int M(int x) => -x;")]
    [InlineData("System.Func<int, int> f;")]
    [InlineData("int[] a = { 1, /* keep */2,};")]
    public async Task RAW458_対象外の記述は検出しない(string source)
    {
        using CodeFixTest test = new(new TokenSpacingCodeFixProvider(), new OperatorSeparatorSpacingAnalyzer());
        Assert.Empty(await test.AnalyzeAsync(test.Create("class C { " + source + " }")));
    }

    /// <summary>
    /// 片方だけの有効化や、カンマの後ろを先に直した場合でも各境界に同じ規則を適用します。
    /// </summary>
    [Theory]
    [InlineData("RAW457", "1, 2")]
    [InlineData("RAW459", "1 , 2")]
    [InlineData("none", "1, 2")]
    public async Task RAW459_カンマと連続スペースを重複して修正しない(string disabled, string expected)
    {
        using CodeFixTest test = new(new TokenSpacingCodeFixProvider(), new OperatorSeparatorSpacingAnalyzer());
        string config = $"[*.cs]\ndotnet_diagnostic.{disabled}.severity = none";
        Document document = test.Create("class C { int[] a = { 1 ,  2 }; }", config: config);
        string result = "class C { int[] a = { " + expected + " }; }";
        await test.VerifyAsync(document, result);
        if (disabled == "none")
        {
            var diagnostics = await test.AnalyzeAsync(document);
            var updated = await test.ApplyAllAsync(document, [.. diagnostics.Reverse(), diagnostics[0]]);
            Assert.Equal(result, (await updated.GetTextAsync()).ToString());
            var first = Assert.Single(await test.ActionsAsync(document, diagnostics.Single(static d => d.Id == "RAW457")));
            await test.VerifyAsync(await CodeFixTest.ApplyAsync(document, first), result);
        }
    }
}
