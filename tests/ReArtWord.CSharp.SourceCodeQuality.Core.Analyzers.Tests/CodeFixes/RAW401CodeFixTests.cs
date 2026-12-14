using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 同じ空行を指す診断と、空行数の異なる境界を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW401CodeFixTests
{
    /// <summary>
    /// 個別修正と一括修正の結果を文書全体で比較します。
    /// </summary>
    [Theory]
    [InlineData("void M()\n{\n\n\n    // first\n    M();\n    // next\n    M();\n}", "void M()\n{\n    // first\n    M();\n\n    // next\n    M();\n}")]
    [InlineData("void A() { } // end\r\n/// <summary>B</summary>\r\nvoid B() { }", "void A() { } // end\r\n\r\n/// <summary>B</summary>\r\nvoid B() { }")]
    [InlineData("void A() { }\n\n \n\n// B\nvoid B() { }", "void A() { }\n\n// B\nvoid B() { }")]
    [InlineData("[System.Obsolete]\n\n[System.CLSCompliant(false)]\n \nvoid A() { }", "[System.Obsolete]\n[System.CLSCompliant(false)]\nvoid A() { }")]
    [InlineData("    void A() { } void B() { } void D() { }", "    void A() { }\n\n    void B() { }\n\n    void D() { }")]
    [InlineData("void A() { void L() {\n\n\nL(); } System.Action a = () => {\n\n\nL(); }; }", "void A() { void L() {\n\nL(); } System.Action a = () => {\n\nL(); }; }")]
    [InlineData("void A() { string s = @\"a\n\n\nb\"; /* a\n\n\nb */\n\n\nA(); }", "void A() { string s = @\"a\n\n\nb\"; /* a\n\n\nb */\n\nA(); }")]
    public async Task RAW401_修正範囲と再解析結果を確認する(string source, string expected)
    {
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new CommentSpacingAnalyzer(), new MemberSpacingAnalyzer(), new ExecutableBlankLineAnalyzer());
        await test.VerifyAsync(test.Create("class C\n{\n" + source + "\n}"), "class C\n{\n" + expected + "\n}");
    }

    /// <summary>
    /// 診断があっても安全に修正できない場合は候補を出しません。
    /// </summary>
    [Theory]
    [InlineData("[System.Obsolete]\n\n// explanation\nvoid M() { }")]
    [InlineData("[System.Obsolete]\n// explanation\nvoid M() { }")]
    [InlineData("void M() { }\n#if true\nvoid N() { }\n#endif")]
    public async Task RAW401_自動修正できない場合は候補を出さない(string source)
    {
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new CommentSpacingAnalyzer(), new MemberSpacingAnalyzer(), new ExecutableBlankLineAnalyzer());
        Document document = test.Create("class C\n{\n" + source + "\n}");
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
    [InlineData("void M() {\n#if false\n\n\nM();\n#endif\n}")]
    public async Task RAW401_対象外の記述は検出しない(string source)
    {
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new CommentSpacingAnalyzer(), new MemberSpacingAnalyzer(), new ExecutableBlankLineAnalyzer());
        Assert.Empty(await test.AnalyzeAsync(test.Create("class C\n{\n" + source + "\n}")));
    }

    /// <summary>
    /// 一方の規則を無効にした場合は、残る規則の空行数を使います。
    /// </summary>
    [Theory]
    [InlineData("RAW431", "")]
    [InlineData("RAW402", "\n")]
    public async Task RAW431_ブロック直後の空行を単独で修正する(string disabled, string blank)
    {
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new CommentSpacingAnalyzer(), new ExecutableBlankLineAnalyzer());
        const string first = "class C { void M() {\n";
        const string last = "// start\nM(); } }";
        string config = $"[*.cs]\ndotnet_diagnostic.{disabled}.severity = none";
        await test.VerifyAsync(test.Create(first + "\n\n\n" + last, config: config), first + blank + last);
    }
}
