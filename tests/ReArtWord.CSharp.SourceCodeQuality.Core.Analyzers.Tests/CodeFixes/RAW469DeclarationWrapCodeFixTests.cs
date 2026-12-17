using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 仮引数をまとめる範囲ごとに、診断位置、候補名と修正後の宣言を検証します。
/// </summary>
public sealed class RAW469DeclarationWrapCodeFixTests
{
    private const string SingleLine = "メソッド名から「)」までを1行にまとめてください。";
    private const string AfterOpen = "すべての仮引数を「(」の次の行にまとめてください。";
    private const string SingleTitle = "メソッド名と仮引数を1行にまとめる";
    private const string AfterOpenTitle = "仮引数を「(」の次の行にまとめる";

    /// <summary>
    /// 全体または仮引数部分が収まる場合は、取り除く最初の改行だけを示します。
    /// </summary>
    [Theory]
    [InlineData("Sum(\n  int x,\n  int y\n)", "Sum(int x, int y)", 17, SingleLine, SingleTitle, 0)]
    [InlineData("Sum  \r\n(int x, int y)", "Sum(int x, int y)", 17, SingleLine, SingleTitle, 0)]
    [InlineData("Sum(\n)", "Sum()", 5, SingleLine, SingleTitle, 0)]
    [InlineData("Sum(\r\n  int x,\r\n  int y\r\n)", "Sum(\r\n  int x, int y)", 13, AfterOpen, AfterOpenTitle, 1)]
    [InlineData("Sum(\n  int x, int y\n)", "Sum(\n  int x, int y)", 13, AfterOpen, AfterOpenTitle, 1)]
    [InlineData("Sum(int x,\r\n    int y)", "Sum(\r\n    int x, int y)", 16, AfterOpen, AfterOpenTitle, 0)]
    public async Task RAW469_一つの宣言に一件だけ報告する(
        string before, string after, int threshold, string message, string title, int index)
    {
        using CodeFixTest test = new(new DeclarationWrapCodeFixProvider(), new DeclarationWrapAnalyzer());
        string source = $"interface I {{ int {before}; }}";
        Document document = Configure(test.Create(source), threshold);
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document).ConfigureAwait(true));
        Assert.Equal(message, diagnostic.GetMessage(CultureInfo.InvariantCulture));
        Assert.Equal(BreakAt(source, index), diagnostic.Location.SourceSpan);
        Assert.Equal(title, Assert.Single(await test.ActionsAsync(document, diagnostic).ConfigureAwait(true)).Title);
        await test.VerifyAsync(document, $"interface I {{ int {after}; }}").ConfigureAwait(true);
    }

    /// <summary>
    /// 2行で27桁、3行で41桁の場合、個別修正では選択した側だけをまとめ、一括修正でも幅を超えません。
    /// </summary>
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task RAW469_隣接行の候補が重なったら結合後の幅で次の行を判定する(string newline)
    {
        using CodeFixTest test = new(new DeclarationWrapCodeFixProvider(), new DeclarationWrapAnalyzer());
        string indent = newline + "    ";
        string header = "abstract class C { public abstract int Sum(" + indent + "int a, int b,";
        const string middle = "int c, int d,";
        const string last = "int e, int f); }";
        string source = header + indent + middle + indent + last;
        Document document = Configure(test.Create(source), 27);
        var diagnostics = await test.AnalyzeAsync(document).ConfigureAwait(true);
        Assert.Equal(2, diagnostics.Length);
        for (int i = 0; i < diagnostics.Length; i++)
        {
            Diagnostic diagnostic = diagnostics[i];
            Assert.Equal("この改行を削除し、前後の仮引数を同じ行にしてください。", diagnostic.GetMessage(CultureInfo.InvariantCulture));
            Assert.Equal(BreakAt(source, i + 1), diagnostic.Location.SourceSpan);
            var action = Assert.Single(await test.ActionsAsync(document, diagnostic).ConfigureAwait(true));
            Assert.Equal("前後2行の仮引数をまとめる", action.Title);
            Document changed = await CodeFixTest.ApplyAsync(document, action).ConfigureAwait(true);
            string expected = header + (i == 0 ? " " : indent) + middle + (i == 1 ? " " : indent) + last;
            Assert.Equal(expected, (await changed.GetTextAsync().ConfigureAwait(true)).ToString());
            Assert.Empty(await test.AnalyzeAsync(changed).ConfigureAwait(true));
        }

        Document batch = await test.ApplyAllAsync(document, [diagnostics[1], diagnostics[0], diagnostics[1]]).ConfigureAwait(true);
        Assert.Equal(header + " " + middle + indent + last, (await batch.GetTextAsync().ConfigureAwait(true)).ToString());
        Assert.Empty(await test.AnalyzeAsync(batch).ConfigureAwait(true));
    }

    /// <summary>
    /// 型パラメーターや仮引数の修飾子を幅に含め、制約句と式本体を維持します。
    /// </summary>
    [Theory]
    [InlineData(51, "")]
    [InlineData(50, "\n  ")]
    [InlineData(40, "\n  ")]
    public async Task RAW469_ジェネリック宣言で型と修飾子を保つ(int threshold, string space)
    {
        using CodeFixTest test = new(new DeclarationWrapCodeFixProvider(), new DeclarationWrapAnalyzer());
        const string head = "class C { void Pick<T, U>(";
        const string tail = ") where U : struct => copy = default; }";
        Document document = test.Create(head + "\n  ref T item,\n  out U copy,\n  params T[] rest" + tail);
        await test.VerifyAsync(Configure(document, threshold), head + space + "ref T item, out U copy, params T[] rest" + tail)
            .ConfigureAwait(true);
    }

    /// <summary>
    /// 属性、タプル型、既定値のカンマや仮引数の内部の空白はそのままにします。
    /// </summary>
    [Fact]
    public async Task RAW469_仮引数リスト直下の区切りだけを整える()
    {
        using CodeFixTest test = new(new DeclarationWrapCodeFixProvider(), new DeclarationWrapAnalyzer());
        const string head = "class TagAttribute(string key, int id) : System.Attribute { } interface I { void Plot(";
        const string first = "[Tag(\"x,y\", 1)] (int x,int y) point";
        const string last = "string label = \"a,  b\"";
        Document document = test.Create(head + "\n  " + first + " ,\n  " + last + " \n); }");
        await test.VerifyAsync(document, head + first + ", " + last + "); }").ConfigureAwait(true);
    }

    /// <summary>
    /// 全角の幅は既定で2桁とし、端数は合計する前に丸めません。
    /// </summary>
    [Theory]
    [InlineData(null, 20, "")]
    [InlineData(null, 19, "\n  ")]
    [InlineData("1.5", 18, "")]
    [InlineData("1.5", 17, "\n  ")]
    public async Task RAW469_全角の表示幅を診断と修正で共用する(string? width, int threshold, string gap)
    {
        using CodeFixTest test = new(new DeclarationWrapCodeFixProvider(), new DeclarationWrapAnalyzer());
        const string head = "interface I { void 記録(";
        Document document = Configure(test.Create(head + "\n  int 甲,\n  int 乙); }"), threshold, width);
        await test.VerifyAsync(document, head + gap + "int 甲, int 乙); }").ConfigureAwait(true);
    }

    /// <summary>
    /// コメント、指示行、無効な分岐、複数行の既定値をまたいで結合しません。
    /// </summary>
    [Theory]
    [InlineData("int x, // 横\n  int y")]
    [InlineData("int x,\n  /* 縦 */ int y")]
    [InlineData("int x,\n#if false\n  int unused,\n#endif\n  int y")]
    [InlineData("int x,\n#if true\n  int y\n#else\n  int z\n#endif\n")]
    [InlineData("\n  int x = 1 +\n      2,\n  int y = 3")]
    [InlineData("\n  string x = @\"a,\nb\",\n  int y = 3")]
    [InlineData("\n  string x = \"\"\"\n  a,\n  b\n  \"\"\",\n  int y = 3")]
    public async Task RAW469_一括修正でも安全に結合できない仮引数は維持する(string parameters)
    {
        using CodeFixTest test = new(new DeclarationWrapCodeFixProvider(), new DeclarationWrapAnalyzer());
        string header = "interface I { void Draw(" + parameters + "); void Clear(";
        await test.VerifyAsync(test.Create(header + "\n  int x,\n  int y); }"), header + "int x, int y); }").ConfigureAwait(true);
    }

    /// <summary>
    /// 指定した行の改行コードの範囲を取得します。
    /// </summary>
    private static TextSpan BreakAt(string source, int index)
    {
        TextLine line = SourceText.From(source).Lines[index];
        return TextSpan.FromBounds(line.End, line.EndIncludingLineBreak);
    }

    /// <summary>
    /// プロジェクトで宣言の基準値と全角の表示幅を指定します。
    /// </summary>
    private static Document Configure(Document document, int threshold, string? width = null)
    {
        string config = $"<Project><RAW469DeclarationWrapThreshold>{threshold}</RAW469DeclarationWrapThreshold>"
            + $"<RAW456FullWidthCharacterWidth>{width}</RAW456FullWidthCharacterWidth></Project>";
        return document.Project.AddAdditionalDocument("App.csproj", config, filePath: "App.csproj").Project.GetDocument(document.Id)!;
    }
}
