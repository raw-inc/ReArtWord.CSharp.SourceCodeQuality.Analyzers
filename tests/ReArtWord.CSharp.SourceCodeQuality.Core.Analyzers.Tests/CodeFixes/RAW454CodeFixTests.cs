using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// タブ幅と空白の開始位置に合わせた変換を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW454CodeFixTests
{
    /// <summary>
    /// 個別修正と一括修正の結果を文書全体で比較します。
    /// </summary>
    [Theory]
    [InlineData("class C\n{\n  \t\tint n;\n}", "class C\n{\n        int n;\n}")]
    [InlineData("class C { int\t\tn\t=\t1; }", "class C { int n = 1; }")]
    [InlineData("class C { int[] a = { 1\t,\t2 }; }", "class C { int[] a = { 1, 2 }; }")]
    [InlineData("class C { string\ts = \" \t \"; //\t保持\n}", "class C { string s = \" \t \"; //\t保持\n}")]
    public async Task RAW454_修正範囲と再解析結果を確認する(string source, string expected)
    {
        using CodeFixTest test = new(new WhitespaceTabCodeFixProvider(), new WhitespaceTabAnalyzer());
        await test.VerifyAsync(test.Create(source), expected);
    }

    /// <summary>
    /// 診断があっても安全に修正できない場合は候補を出しません。
    /// </summary>
    [Theory]
    [InlineData("class C { int M(bool b) => b\t? 1\n                             : 2; }")]
    public async Task RAW454_自動修正できない場合は候補を出さない(string source)
    {
        using CodeFixTest test = new(new WhitespaceTabCodeFixProvider(), new WhitespaceTabAnalyzer());
        Document document = test.Create(source);
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.NotEmpty(diagnostics);
        foreach (Diagnostic item in diagnostics)
        {
            Assert.Empty(await test.ActionsAsync(document, item));
        }
    }

    /// <summary>
    /// 検査対象外のコードには修正の起点となる診断がありません。
    /// </summary>
    [Theory]
    [InlineData("class C { char c = '\t'; /*\t*/ }")]
    [InlineData("#if false\n\tclass C { }\n#endif")]
    public async Task RAW454_対象外の記述は検出しない(string source)
    {
        using CodeFixTest test = new(new WhitespaceTabCodeFixProvider(), new WhitespaceTabAnalyzer());
        Assert.Empty(await test.AnalyzeAsync(test.Create(source)));
    }

    /// <summary>
    /// ファイルごとのタブ幅を使い、スペースの後は次のタブ位置まで進みます。
    /// </summary>
    [Theory]
    [InlineData("tab_width = 2", 2, "\n")]
    [InlineData("tab_width = 4", 4, "\r\n")]
    [InlineData("indent_size = 2\ntab_width = 8", 8, "\n")]
    [InlineData("indent_size = 2", 2, "\r\n")]
    public async Task RAW454_ファイル別のタブ幅を使う(string setting, int width, string newline)
    {
        using CodeFixTest test = new(new WhitespaceTabCodeFixProvider(), new WhitespaceTabAnalyzer(), new OperatorSeparatorSpacingAnalyzer());
        string config = "[Other.cs]\ntab_width = 3\n[Target.cs]\n" + setting;
        string start = "class C {" + newline;
        string end = newline + "}";
        await test.VerifyAsync(test.Create(start + " \tint\tn\t=\t1;" + end, config: config),
            start + new string(' ', width) + "int n = 1;" + end);
    }
}
