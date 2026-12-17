using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 波括弧の補完と開き波括弧の配置を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW441CodeFixTests
{
    // RAW452 単独の検証では、短い仮引数リストも折り返したままにします。
    private const string KeepParameterBreaks = "[Target.cs]\ndotnet_diagnostic.RAW469.severity = none";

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
    /// 折り返した宣言では、余分な空白と改行だけをまとめて示し、本体は変更しません。
    /// </summary>
    [Theory]
    [InlineData("\n", " ")]
    [InlineData("\n", "\t  ")]
    [InlineData("\n", "\n    ")]
    [InlineData("\r\n", "\r\n")]
    [InlineData("\r\n", " \t\r\n\r\n\t ")]
    public async Task RAW452_閉じ丸括弧から本体までの空白だけを削除する(string newline, string gap)
    {
        ArgumentNullException.ThrowIfNull(gap);
        using CodeFixTest test = new(new BraceCodeFixProvider(), new BracePlacementAnalyzer());
        string header = "class C\n{\n    int Area(\n        int width, // 幅\n        int height)".ReplaceLineEndings(newline);
        string body = "{\n        return width * height;\n    }\n}".ReplaceLineEndings(newline);
        Document document = test.Create(header + gap + body);
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document));
        Assert.Equal("RAW452", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(new TextSpan(header.Length, gap.Length), diagnostic.Location.SourceSpan);
        Assert.Equal("仮引数を折り返した場合は、開き波括弧を閉じ丸括弧の直後に置いてください。", diagnostic.GetMessage(CultureInfo.InvariantCulture));
        Assert.Equal("開き波括弧を閉じ丸括弧の直後に置く", Assert.Single(await test.ActionsAsync(document, diagnostic)).Title);
        await test.VerifyAsync(document, header + body);
    }

    /// <summary>
    /// 仮引数リストの外側だけの改行や、制約、メソッド以外のブロックでは次行に配置します。
    /// </summary>
    [Theory]
    [InlineData("void Draw(int x, int y)", "")]
    [InlineData("void Draw(int x, int y)", " ")]
    [InlineData("[System.Obsolete]\n    public\n    static void\n    Draw(int x, int y)", " ")]
    [InlineData("void Draw\n    (int x, int y)", "")]
    [InlineData("void Draw<T>(\n        T value) where T : new()", "")]
    [InlineData("C(\n        int size)", " ")]
    [InlineData("class Layer(\n        int size)", "")]
    public async Task RAW452_次行配置が必要な宣言では改行を案内する(string declaration, string space)
    {
        ArgumentNullException.ThrowIfNull(space);
        using CodeFixTest test = new(new BraceCodeFixProvider(), new BracePlacementAnalyzer());
        string header = "class C\n{\n    " + declaration;
        const string body = "{\n    }\n}";
        Document document = test.Create(header + space + body);
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document));
        Assert.Equal(new TextSpan(header.Length + space.Length, 1), diagnostic.Location.SourceSpan);
        Assert.Contains("次の行", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Equal("開き波括弧を次の行に置く", Assert.Single(await test.ActionsAsync(document, diagnostic)).Title);
        await test.VerifyAsync(document, header + "\n    " + body);
    }

    /// <summary>
    /// 丸括弧の途中で改行していてもローカル関数や制御文では次行への移動を求めます。
    /// </summary>
    [Theory]
    [InlineData("void Local(\n            int size)")]
    [InlineData("if (\n            value != 0)")]
    [InlineData("System.Action<int> draw = (\n            int width) =>", ";")]
    public async Task RAW452_メソッド内のブロックは次の行に置く(string statement, string suffix = "")
    {
        using CodeFixTest test = new(new BraceCodeFixProvider(), new BracePlacementAnalyzer());
        string header = "class C\n{\n    void Draw(\n        int value){\n        " + statement;
        string tail = "{\n        }" + suffix + "\n    }\n}";
        await test.VerifyAsync(test.Create(header + " " + tail), header + "\n        " + tail);
    }

    /// <summary>
    /// 宣言の長さや仮引数の数ではなく、丸括弧の間の改行に合わせて両方向に一括修正します。
    /// </summary>
    [Fact]
    public async Task RAW452_改行と連結を同時に行ってもトークン列を保つ()
    {
        using CodeFixTest test = new(new BraceCodeFixProvider(), new BracePlacementAnalyzer());
        const string parameters = "string productName, string warehouseName, int availableQuantity, int reservedQuantity, int damagedQuantity, int reorderPoint";
        const string first = "class C\n{\n    void Count(" + parameters + ")";
        const string second = "{ }\n\n    void Store(\n        " + parameters + ")";
        const string third = "{ }\n\n    void Clear(int value\n    )";
        const string end = "{ }\n}";
        string source = first + " " + second + "\n    " + third + "  " + end;
        string expected = first + "\n    " + second + third + end;
        Document document = test.Create(source, config: KeepParameterBreaks);
        await test.VerifyAsync(document, expected);
        Document updated = await test.ApplyAllAsync(document, await test.AnalyzeAsync(document));
        Assert.Equal(Tokens((await document.GetSyntaxRootAsync())!), Tokens((await updated.GetSyntaxRootAsync())!));

        static IEnumerable<(SyntaxKind Kind, string Text)> Tokens(SyntaxNode root) =>
            root.DescendantTokens().Select(static t => (t.Kind(), t.Text));
    }

    /// <summary>
    /// 連結する箇所以外のコメント、指示行、空の本体はそのまま残します。
    /// </summary>
    [Fact]
    public async Task RAW452_一括修正でコメントや指示行を巻き込まない()
    {
        using CodeFixTest test = new(new BraceCodeFixProvider(), new BracePlacementAnalyzer());
        const string header = "class C\n{\n    void Reset(\n    )";
        const string rest = """
            { }

                void Record(
                    int value) /* 保持 */ { }

                void Clear(
                    int size)
            #if true
                { }
            #endif

                void Check(
                    int value)
            """;
        const string body = "{\n#warning 確認用\n    }\n}";
        Document document = test.Create(header + "\n    " + rest + " " + body, config: KeepParameterBreaks);
        await test.VerifyAsync(document, header + rest + body);
    }

    /// <summary>
    /// 本体を持たないメソッド、式形式、初期化子、入れ子のブロックを連結しません。
    /// </summary>
    [Fact]
    public async Task RAW452_メソッド本体以外の波括弧は仮引数の改行に影響されない()
    {
        const string source = """
            abstract class C
            {
                public abstract int Count(
                    int size);

                public object Create(
                    int size) => new object { };

                public int Value
                {
                    get
                    {
                        return 1;
                    }
                }

                public void Draw(
                    int size){
                    void Local(
                        int width)
                    {
                    }

                    System.Action<int> action = (
                        int width) =>
                    {
                    };

                    if (
                        size != 0)
                    {
                        action(size);
                    }
                }
            }
            """;
        using CodeFixTest test = new(new BraceCodeFixProvider(), new BracePlacementAnalyzer());
        Assert.Empty(await test.AnalyzeAsync(test.Create(source)));
    }

    /// <summary>
    /// タブや連続スペースを先に直しても、余分なスペースや字下げを残しません。
    /// </summary>
    [Theory]
    [InlineData("RAW454", "\t")]
    [InlineData("RAW454", "\t \n\t")]
    [InlineData("RAW457", "   ")]
    public async Task RAW452_空白の修正でも折り返した宣言の波括弧を連結する(string id, string gap)
    {
        const string header = "class C\n{\n    void Record(\n        int value)";
        const string body = "{\n    }\n}";
        using CodeFixTest spacing = id == "RAW454"
            ? new(new WhitespaceTabCodeFixProvider(), new WhitespaceTabAnalyzer())
            : new(new TokenSpacingCodeFixProvider(), new OperatorSeparatorSpacingAnalyzer());
        using CodeFixTest braces = new(new BraceCodeFixProvider(), new BracePlacementAnalyzer(),
            new WhitespaceTabAnalyzer(), new OperatorSeparatorSpacingAnalyzer());
        Document document = spacing.Create(header + gap + body, config: KeepParameterBreaks);
        await spacing.VerifyAsync(document, header + body);
        var diagnostics = await braces.AnalyzeAsync(document);
        Assert.Contains(diagnostics, d => d.Id == id);
        Diagnostic brace = Assert.Single(diagnostics, static d => d.Id == "RAW452");
        Document updated = await braces.ApplyAllAsync(document, [brace]);
        Assert.Equal(header + body, (await updated.GetTextAsync()).ToString());
        Assert.Empty(await braces.AnalyzeAsync(updated));
    }

    /// <summary>
    /// RAW452 を無効にしたファイルでは、空白の修正だけで宣言の書式を変えません。
    /// </summary>
    [Theory]
    [InlineData("RAW454", "\t", "", "[Target.cs]\ndotnet_diagnostic.RAW452.severity = none")]
    [InlineData("RAW457", "  ", "", "[Target.cs]\ndotnet_diagnostic.RAW452.severity = none")]
    [InlineData("RAW454", "\t", "#pragma warning disable RAW452\n", null)]
    [InlineData("RAW457", "  ", "#pragma warning disable RAW452\n", null)]
    public async Task RAW452_無効な場合は空白の修正で波括弧を連結しない(string id, string gap, string directive, string? config)
    {
        string header = directive + "class C\n{\n    void Record(\n        int value)";
        const string body = "{\n    }\n}";
        using CodeFixTest spacing = id == "RAW454"
            ? new(new WhitespaceTabCodeFixProvider(), new WhitespaceTabAnalyzer())
            : new(new TokenSpacingCodeFixProvider(), new OperatorSeparatorSpacingAnalyzer());
        Document document = spacing.Create(header + gap + body, config: config);
        await spacing.VerifyAsync(document, header + " " + body);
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
