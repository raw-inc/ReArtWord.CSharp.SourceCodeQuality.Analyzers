using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 入れ子の呼び出しや他の書式規則と組み合わせた場合の修正範囲を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW468InvocationWrapInteractionTests
{
    /// <summary>
    /// 入れ子の型引数、タプル、文字列のカンマや式内の空白を外側の区切りにしません。
    /// </summary>
    [Fact]
    public async Task RAW468_リスト直下の空白と改行だけを整える()
    {
        using CodeFixTest test = new(new InvocationWrapCodeFixProvider(), new InvocationWrapAnalyzer());
        const string header = "class C { T Pick<T, U>(T a, U b) => a; void Save(params object[] args) => ";
        const string before = "Save( \n   Pick<int,int>(1,2) ,\n  (3,4),  \"a,  b\", 5 /* 値 */ + 6 \n); }";
        const string after = "Save(Pick<int,int>(1,2), (3,4), \"a,  b\", 5 /* 値 */ + 6); }";
        await test.VerifyAsync(test.Create(header + before), header + after);
    }

    /// <summary>
    /// 個別修正では内側だけ、一括修正では内側の結合で初めて1行に収まる外側も対象にします。
    /// </summary>
    [Fact]
    public async Task RAW468_一括修正で内側から順に再判定する()
    {
        using CodeFixTest test = new(new InvocationWrapCodeFixProvider(), new InvocationWrapAnalyzer());
        const string header = "class C { int F(params int[] items) => ";
        const string before = "F(\n 0) + F(\n F(\n  F(\n   1,\n   2), 3),\n 4); }";
        const string single = "F(\n 0) + F(\n F(\n  F(1, 2), 3),\n 4); }";
        const string after = "F(0) + F(F(F(1, 2), 3), 4); }";
        Document document = test.Create(header + before);
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.Equal(2, diagnostics.Length);
        var action = Assert.Single(await test.ActionsAsync(document, diagnostics[1]));
        Document changed = await CodeFixTest.ApplyAsync(document, action);
        Assert.Equal(header + single, (await changed.GetTextAsync()).ToString());
        Assert.Equal(2, (await test.AnalyzeAsync(changed)).Length);
        Document batch = await test.ApplyAllAsync(document, diagnostics);
        Assert.Equal(header + after, (await batch.GetTextAsync()).ToString());
        Assert.Empty(await test.AnalyzeAsync(batch));
    }

    /// <summary>
    /// 途中の呼び出しに独自の折り返しがなくても、一番外側の行幅を再判定します。
    /// </summary>
    [Fact]
    public async Task RAW468_中間の呼び出しが修正不要でも外側をまとめる()
    {
        using CodeFixTest test = new(new InvocationWrapCodeFixProvider(), new InvocationWrapAnalyzer());
        const string header = "class C { int Sum(params int[] values) => ";
        Document document = test.Create(header + "Sum(\n  Sum(Sum(\n    1, 2)),\n  3); }");
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.Single(diagnostics);
        Document batch = await test.ApplyAllAsync(document, diagnostics);
        Assert.Equal(header + "Sum(Sum(Sum(1, 2)), 3); }", (await batch.GetTextAsync()).ToString());
        Assert.Empty(await test.AnalyzeAsync(batch));
    }

    /// <summary>
    /// 改行をまたぐとコメント、指示行、文字列や式の配置が変わる場合はそのまま残します。
    /// </summary>
    [Theory]
    [InlineData("1, // 寸法\n  2")]
    [InlineData("1,\n  /* 寸法 */ 2")]
    [InlineData("1,\n#if false\n  99,\n#endif\n  2")]
    [InlineData("1,\n#if true\n  2\n#else\n  3\n#endif\n")]
    [InlineData("\n  @\"a,\nb\",\n  2")]
    [InlineData("\n  \"\"\"\n  a,\n  b\n  \"\"\",\n  2")]
    [InlineData("\n  new C\n  {\n      X = 1,\n      Y = 2\n  },\n  3")]
    [InlineData("\n  (System.Action)(() =>\n  {\n      X = 0;\n\n  }),\n  2")]
    [InlineData("\n  1 +\n  2,\n  3")]
    public async Task RAW468_保護する境界と式内部を一括修正でも維持する(string values)
    {
        using CodeFixTest test = new(new InvocationWrapCodeFixProvider(), new InvocationWrapAnalyzer());
        string header = "class C { int X, Y; void F(params object[] data) { F(" + values + "); ";
        Document document = test.Create(header + "F(\n  4,\n  5); } }");
        await test.VerifyAsync(document, header + "F(4, 5); } }");
    }

    /// <summary>
    /// 外側の改行を除いても、呼び出し先が受け取る引数の式は変更しません。
    /// </summary>
    [Fact]
    public async Task RAW468_取得対象の式の前後はまとめられる()
    {
        using CodeFixTest test = new(new InvocationWrapCodeFixProvider(), new InvocationWrapAnalyzer());
        const string header = "using System.Runtime.CompilerServices; class C { "
            + "string Show(int n, [CallerArgumentExpression(\"n\")] string text = \"\") => text; string M() => ";
        await test.VerifyAsync(test.Create(header + "Show(\n  n: 1+2\n); }"), header + "Show(n: 1+2); }");
    }

    /// <summary>
    /// 三項演算子の条件の幅が変わったら、整列していたコロンも移します。
    /// </summary>
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task RAW468_RAW456と空白規則を満たす位置に揃える(string newline)
    {
        using CodeFixTest test = new(new InvocationWrapCodeFixProvider(), new InvocationWrapAnalyzer(),
            new TernaryExpressionStyleAnalyzer(), new OperatorSeparatorSpacingAnalyzer());
        string header = "class C { bool Has(int a, int b) => a < b; int M() =>" + newline;
        string before = header + "    Has(" + newline + "        1," + newline + "        2) ? 1" + newline + "           : 0; }";
        string after = header + "    Has(1, 2) ? 1" + newline + "              : 0; }";
        await test.VerifyAsync(test.Create(before), after);
    }

    /// <summary>
    /// 空白の違反が同時にある場合でも、引数内の演算子は空白規則の修正に任せます。
    /// </summary>
    [Fact]
    public async Task RAW468_RAW457からRAW459と併用しても式を変えない()
    {
        using CodeFixTest wrap = new(new InvocationWrapCodeFixProvider(), new InvocationWrapAnalyzer(), new OperatorSeparatorSpacingAnalyzer());
        const string header = "class C { void Add(params int[] values) => ";
        Document document = wrap.Create(header + "Add(\n  1 ,  2,\n  3+4); }");
        var diagnostics = await wrap.AnalyzeAsync(document);
        Assert.Contains(diagnostics, static d => d.Id == "RAW457");
        Assert.Contains(diagnostics, static d => d.Id == "RAW458");
        Assert.Contains(diagnostics, static d => d.Id == "RAW459");
        Document changed = await wrap.ApplyAllAsync(document, [Assert.Single(diagnostics, static d => d.Id == "RAW468")]);
        Assert.Equal(header + "Add(1, 2, 3+4); }", (await changed.GetTextAsync()).ToString());
        Assert.Equal("RAW458", Assert.Single(await wrap.AnalyzeAsync(changed)).Id);
        using CodeFixTest spaces = new(new TokenSpacingCodeFixProvider(), new InvocationWrapAnalyzer(), new OperatorSeparatorSpacingAnalyzer());
        await spaces.VerifyAsync(changed, header + "Add(1, 2, 3 + 4); }");
    }
}
