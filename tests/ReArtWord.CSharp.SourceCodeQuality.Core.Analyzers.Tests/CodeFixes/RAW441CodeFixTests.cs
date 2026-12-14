using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 波括弧の補完と既存の波括弧の改行を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW441CodeFixTests
{
    /// <summary>
    /// 個別修正と一括修正の結果を文書全体で比較します。
    /// </summary>
    [Theory]
    [InlineData("if (a) F(); else if (b) F(); else F();", "if (a)\n{\n    F();\n}\nelse if (b)\n{\n    F();\n}\nelse\n{\n    F();\n}")]
    [InlineData("if (a) if (b) F(); else F();", "if (a)\n{\n    if (b)\n    {\n        F();\n    }\n    else\n    {\n        F();\n    }\n}")]
    [InlineData("for (int i = 0; i < 2; i++) while (a) F();", "for (int i = 0; i < 2; i++)\n{\n    while (a)\n    {\n        F();\n    }\n}")]
    [InlineData("foreach (int i in new[] { 1 })\n    F(); // end", "foreach (int i in new[] { 1 })\n{\n    F(); // end\n}")]
    [InlineData("if (a) // start\n    F(\n        );", "if (a) // start\n{\n    F(\n        );\n}")]
    [InlineData("if (a) {\n    F();\n}", "if (a)\n{\n    F();\n}")]
    public async Task RAW441_修正範囲と再解析結果を確認する(string source, string expected)
    {
        using CodeFixTest test = new(new BraceCodeFixProvider(), new ControlFlowStyleAnalyzer(), new BracePlacementAnalyzer());
        await test.VerifyAsync(test.Create("class C\n{\nvoid F(bool a = false, bool b = false)\n{\n" + source + "\n}\n}"), "class C\n{\nvoid F(bool a = false, bool b = false)\n{\n" + expected + "\n}\n}");
    }

    /// <summary>
    /// 診断があっても安全に修正できない場合は候補を出しません。
    /// </summary>
    [Theory]
    [InlineData("if (a)\n#if true\n    F();\n#endif")]
    [InlineData("if (a) int.TryParse(\"1\", out var x);")]
    public async Task RAW441_自動修正できない場合は候補を出さない(string source)
    {
        using CodeFixTest test = new(new BraceCodeFixProvider(), new ControlFlowStyleAnalyzer(), new BracePlacementAnalyzer());
        Document document = test.Create("class C\n{\nvoid F(bool a = false, bool b = false)\n{\n" + source + "\n}\n}");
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
    [InlineData("var data = new C { }; string s = $\"{data}\";")]
    public async Task RAW441_対象外の記述は検出しない(string source)
    {
        using CodeFixTest test = new(new BraceCodeFixProvider(), new ControlFlowStyleAnalyzer(), new BracePlacementAnalyzer());
        Assert.Empty(await test.AnalyzeAsync(test.Create("class C\n{\nvoid F(bool a = false, bool b = false)\n{\n" + source + "\n}\n}")));
    }

    /// <summary>
    /// 既存の波括弧は直前だけを改行し、トークンと初期化子を保ちます。
    /// </summary>
    [Fact]
    public async Task RAW452_宣言とアクセサーとswitchのトークンを維持する()
    {
        using CodeFixTest test = new(new BraceCodeFixProvider(), new BracePlacementAnalyzer());
        const string source = "class C {\r\n    int X { get; set; }\r\n    void F() {\r\n        switch (X) { default: break; }\r\n    }\r\n}";
        const string expected = "class C\r\n{\r\n    int X\r\n    { get; set; }\r\n    void F()\r\n    {\r\n        switch (X)\r\n        { default: break; }\r\n    }\r\n}";
        await test.VerifyAsync(test.Create(source), expected);
        Assert.True(SyntaxFactory.AreEquivalent(SyntaxFactory.ParseCompilationUnit(source), SyntaxFactory.ParseCompilationUnit(expected)));
    }

    /// <summary>
    /// 入れ子の else が内側の if に属し、条件ごとの実行回数が変わらないことを確かめます。
    /// </summary>
    [Fact]
    public async Task RAW442_変更前後の分岐回数が一致する()
    {
        using CodeFixTest test = new(new BraceCodeFixProvider(), new ControlFlowStyleAnalyzer());
        Document before = test.Create("public class C { public static int Run(bool a, bool b)\n{\nint n = 0;\nif (a) if (b) n++; else n += 2;\nreturn n;\n} }");
        Document after = await test.ApplyAllAsync(before, await test.AnalyzeAsync(before));
        Assert.Empty(await test.AnalyzeAsync(after));
        foreach (Document document in new[] { before, after })
        {
            Compilation? compilation = await document.Project.GetCompilationAsync();
            using MemoryStream stream = new();
            Assert.True(compilation!.Emit(stream).Success);
            var run = System.Reflection.Assembly.Load(stream.ToArray()).GetType("C")!.GetMethod("Run")!.CreateDelegate<Func<bool, bool, int>>();
            Assert.Equal(0, run(false, false));
            Assert.Equal(1, run(true, true));
            Assert.Equal(2, run(true, false));
        }
    }
}
