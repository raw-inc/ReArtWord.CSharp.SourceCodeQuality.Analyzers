using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 仮引数をまとめる修正と、波括弧の位置や呼び出し側の折り返しとの関係を検証します。
/// </summary>
public sealed class RAW469DeclarationWrapInteractionTests
{
    private const string Head = "class C\n{\n    void ";
    private const string Tail = "{\n    }\n}";
    private const string Wrapped = "Sum(\n        int x,\n        int y)";
    private const string Single = "Sum(int x, int y)";
    private const string LongName = "Calculate";
    private const string NextLine = "\n    ";

    /// <summary>
    /// 3種類の修正を同時に行い、宣言ごとに折り返しが残るかどうかで波括弧の位置を決めます。
    /// </summary>
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task RAW469_個別と一括で修正後の形に合わせて開き波括弧を配置する(string newline)
    {
        using CodeFixTest test = new(new DeclarationWrapCodeFixProvider(), new DeclarationWrapAnalyzer(), new BracePlacementAnalyzer());
        const string next = "{ }\n\n    void ";
        const string source = Head + Wrapped + next + LongName + Wrapped + next
            + "Draw(\n        int a,\n        int b,\n        int c,\n        int d,\n        int e)" + Tail;
        const string expected = Head + Single + NextLine + next + LongName + "Sum(\n        int x, int y)" + next
            + "Draw(\n        int a, int b, int c,\n        int d, int e)" + Tail;
        Document document = Configure(test.Create(source.ReplaceLineEndings(newline)), "20");
        Assert.All(await test.AnalyzeAsync(document).ConfigureAwait(true), static d => Assert.Equal("RAW469", d.Id));
        await test.VerifyAsync(document, expected.ReplaceLineEndings(newline)).ConfigureAwait(true);
    }

    /// <summary>
    /// 既定の基準値で宣言を1行に戻すときは、波括弧を連結する診断を重ねません。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW469_宣言を1行に戻す前に波括弧の連結を求めない()
    {
        using CodeFixTest test = new(new DeclarationWrapCodeFixProvider(), new DeclarationWrapAnalyzer(), new BracePlacementAnalyzer());
        Document document = test.Create(Head + Wrapped + NextLine + Tail);
        Assert.Equal("RAW469", Assert.Single(await test.AnalyzeAsync(document).ConfigureAwait(true)).Id);
        await test.VerifyAsync(document, Head + Single + NextLine + Tail).ConfigureAwait(true);
    }

    /// <summary>
    /// 1行に戻す場合は連結を案内せず、折り返しが残る場合はどちらを先に直しても同じ配置になります。
    /// </summary>
    [Theory]
    [InlineData("", "", NextLine)]
    [InlineData(LongName, "\n        ", "")]
    public async Task RAW469_どちらの規則から修正しても同じ宣言になる(string prefix, string afterOpen, string beforeBrace)
    {
        using CodeFixTest wrap = new(new DeclarationWrapCodeFixProvider(), new DeclarationWrapAnalyzer(), new BracePlacementAnalyzer());
        using CodeFixTest braces = new(new BraceCodeFixProvider(), new BracePlacementAnalyzer());
        Document document = Configure(wrap.Create(Head + prefix + Wrapped + NextLine + Tail), "20");
        string expected = Head + prefix + "Sum(" + afterOpen + "int x, int y)" + beforeBrace + Tail;
        var diagnostics = await wrap.AnalyzeAsync(document).ConfigureAwait(true);
        Diagnostic declaration = Assert.Single(diagnostics, static d => d.Id == "RAW469");
        if (string.IsNullOrEmpty(afterOpen))
        {
            Assert.Single(diagnostics);
            await wrap.VerifyAsync(document, expected).ConfigureAwait(true);
            return;
        }

        Diagnostic brace = Assert.Single(diagnostics, static d => d.Id == "RAW452");
        var action = Assert.Single(await wrap.ActionsAsync(document, declaration).ConfigureAwait(true));
        Document single = await CodeFixTest.ApplyAsync(document, action).ConfigureAwait(true);
        Document batch = await wrap.ApplyAllAsync(document, [declaration]).ConfigureAwait(true);
        foreach (Document changed in new[] { single, batch })
        {
            Assert.Equal(expected, (await changed.GetTextAsync().ConfigureAwait(true)).ToString());
            Assert.Empty(await wrap.AnalyzeAsync(changed).ConfigureAwait(true));
        }

        Document joined = await braces.ApplyAllAsync(document, [brace]).ConfigureAwait(true);
        Assert.Equal(Head + prefix + Wrapped + Tail, (await joined.GetTextAsync().ConfigureAwait(true)).ToString());
        await wrap.VerifyAsync(joined, expected).ConfigureAwait(true);
    }

    /// <summary>
    /// 制約句があれば折り返しが残っても連結せず、コメントや指示行をまたいで連結しません。
    /// </summary>
    [Theory]
    [InlineData("<T>", " where T : class", " ", NextLine)]
    [InlineData("", " /* 補足 */", " ", " ")]
    [InlineData("", " // 補足", NextLine, NextLine)]
    [InlineData("", "\n#if true\n#endif", NextLine, NextLine)]
    public async Task RAW469_折り返した宣言でも連結できない境界を区別する(string type, string suffix, string gap, string expected)
    {
        using CodeFixTest test = new(new DeclarationWrapCodeFixProvider(), new DeclarationWrapAnalyzer(), new BracePlacementAnalyzer());
        string header = Head + LongName + "Sum" + type + "(\n        int x,";
        Document document = Configure(test.Create(header + "\n        int y)" + suffix + gap + Tail), "20");
        var diagnostics = await test.AnalyzeAsync(document).ConfigureAwait(true);
        Diagnostic declaration = Assert.Single(diagnostics, static d => d.Id == "RAW469");
        Document batch = await test.ApplyAllAsync(document, [declaration]).ConfigureAwait(true);
        Assert.Equal(header + " int y)" + suffix + expected + Tail, (await batch.GetTextAsync().ConfigureAwait(true)).ToString());
        Assert.Empty(await test.AnalyzeAsync(batch).ConfigureAwait(true));
    }

    /// <summary>
    /// 開き波括弧がすでに次の行にある場合は、既存の字下げを維持します。
    /// </summary>
    [Theory]
    [InlineData("\n\t")]
    [InlineData("\n\u3000")]
    public async Task RAW469_仮引数をまとめても開き波括弧の前に空行を増やさない(string indentation)
    {
        using CodeFixTest test = new(new DeclarationWrapCodeFixProvider(), new DeclarationWrapAnalyzer(), new BracePlacementAnalyzer());
        string body = indentation + Tail;
        Document document = test.Create(Head + Wrapped + body);
        var diagnostics = await test.AnalyzeAsync(document).ConfigureAwait(true);
        Diagnostic declaration = Assert.Single(diagnostics, static d => d.Id == "RAW469");
        Document changed = await test.ApplyAllAsync(document, [declaration]).ConfigureAwait(true);
        Assert.Equal(Head + Single + body, (await changed.GetTextAsync().ConfigureAwait(true)).ToString());
        Assert.Empty(await test.AnalyzeAsync(changed).ConfigureAwait(true));
    }

    /// <summary>
    /// ファイル設定または pragma で RAW452 が無効なら、連結も次行への移動も行いません。
    /// </summary>
    [Theory]
    [InlineData("", "[Target.cs]\ndotnet_diagnostic.RAW452.severity = none")]
    [InlineData("#pragma warning disable RAW452\n", null)]
    public async Task RAW469_RAW452無効時は仮引数だけをまとめる(string directive, string? config)
    {
        using CodeFixTest test = new(new DeclarationWrapCodeFixProvider(), new DeclarationWrapAnalyzer(), new BracePlacementAnalyzer());
        const string next = "{ }\n\n    void Calculate";
        string before = directive + Head + Wrapped + next + Wrapped + NextLine + Tail;
        string expected = directive + Head + Single + next + "Sum(\n        int x, int y)" + NextLine + Tail;
        Document document = Configure(test.Create(before, config: config), "20");
        await test.VerifyAsync(document, expected).ConfigureAwait(true);
    }

    /// <summary>
    /// RAW469 が無効な場合、RAW452 は短い仮引数リストでもそのままにして波括弧だけを移動します。
    /// </summary>
    [Theory]
    [InlineData("", "[Target.cs]\ndotnet_diagnostic.RAW469.severity = none")]
    [InlineData("#pragma warning disable RAW469\n", null)]
    public async Task RAW469_無効時はRAW452で折り返しを変えない(string directive, string? config)
    {
        using CodeFixTest test = new(new BraceCodeFixProvider(), new DeclarationWrapAnalyzer(), new BracePlacementAnalyzer());
        string header = directive + Head + Wrapped;
        Document document = test.Create(header + NextLine + Tail, config: config);
        Assert.Equal("RAW452", Assert.Single(await test.AnalyzeAsync(document).ConfigureAwait(true)).Id);
        await test.VerifyAsync(document, header + Tail).ConfigureAwait(true);
    }

    /// <summary>
    /// 片方の基準値だけを変更しても、もう片方は既定の幅を使います。
    /// </summary>
    [Theory]
    [InlineData("1", null, "RAW468", "Sum(\n  int x,\n  int y) => Sum(x, y)")]
    [InlineData(null, "1", "RAW469", "Sum(int x, int y) => Sum(\n  x,\n  y)")]
    public async Task RAW469_RAW468と基準値を独立に設定できる(string? declaration, string? invocation, string id, string expected)
    {
        using CodeFixTest test = new(
            id == "RAW469" ? new DeclarationWrapCodeFixProvider() : new InvocationWrapCodeFixProvider(),
            new DeclarationWrapAnalyzer(), new InvocationWrapAnalyzer());
        const string head = "class C { int ";
        const string source = head + "Sum(\n  int x,\n  int y) => Sum(\n  x,\n  y); }";
        Document document = Configure(test.Create(source), declaration, invocation);
        Assert.Equal(id, Assert.Single(await test.AnalyzeAsync(document).ConfigureAwait(true)).Id);
        await test.VerifyAsync(document, head + expected + "; }").ConfigureAwait(true);
    }

    /// <summary>
    /// 呼び出しと宣言の有効・無効、重大度は別々に指定できます。
    /// </summary>
    [Theory]
    [InlineData("RAW468", "RAW469")]
    [InlineData("RAW469", "RAW468")]
    public async Task RAW469_RAW468と重大度を独立に設定できる(string disabled, string warning)
    {
        using CodeFixTest test = new(new DeclarationWrapCodeFixProvider(), new DeclarationWrapAnalyzer(), new InvocationWrapAnalyzer());
        string config = $"[Target.cs]\ndotnet_diagnostic.{disabled}.severity = none\ndotnet_diagnostic.{warning}.severity = warning";
        Document document = test.Create("class C { int Sum(\n  int x,\n  int y) => Sum(\n  x,\n  y); }", config: config);
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document).ConfigureAwait(true));
        Assert.Equal(warning, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
    }

    /// <summary>
    /// 宣言と呼び出しの基準値を別々に指定します。
    /// </summary>
    private static Document Configure(Document document, string? declaration, string? invocation = null)
    {
        string config = $"<Project><RAW469DeclarationWrapThreshold>{declaration}</RAW469DeclarationWrapThreshold>"
            + $"<RAW468InvocationWrapThreshold>{invocation}</RAW468InvocationWrapThreshold></Project>";
        return document.Project.AddAdditionalDocument("App.csproj", config, filePath: "App.csproj").Project.GetDocument(document.Id)!;
    }
}
