using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 引数をまとめる範囲ごとに、診断位置と修正後のコンパイル、再解析の結果を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW468InvocationWrapCodeFixTests
{
    private const string SingleLine = "メソッド名から「)」までを1行にまとめてください。";
    private const string AfterOpen = "すべての引数を「(」の次の行にまとめてください。";
    private const string Adjacent = "この改行を削除し、前後の引数を同じ行にしてください。";
    private const string SingleTitle = "メソッド名と引数を1行にまとめる";
    private const string AfterOpenTitle = "引数を「(」の次の行にまとめる";

    /// <summary>
    /// 呼び出し全体、引数部分のそれぞれで、取り除く最初の改行を示します。
    /// </summary>
    [Theory]
    [InlineData("Track(\n   1,\n   2\n)", "Track(1, 2)", "11", SingleLine, SingleTitle, 0)]
    [InlineData("Track(1, 2\r\n)", "Track(1, 2)", "11", SingleLine, SingleTitle, 0)]
    [InlineData("Track(\n)", "Track()", "7", SingleLine, SingleTitle, 0)]
    [InlineData("Track(\r\n  1,\r\n  2\r\n)", "Track(\r\n  1, 2)", "5", AfterOpen, AfterOpenTitle, 1)]
    [InlineData("Track(\n  1, 2\n)", "Track(\n  1, 2)", "5", AfterOpen, AfterOpenTitle, 1)]
    [InlineData("Track(1,\r\n    2)", "Track(\r\n    1, 2)", "10", AfterOpen, AfterOpenTitle, 0)]
    public async Task RAW468_先頭の不要な改行に一件報告する(
        string before, string after, string threshold, string message, string title, int breakIndex)
    {
        using CodeFixTest test = new(new InvocationWrapCodeFixProvider(), new InvocationWrapAnalyzer());
        string source = Wrap(before);
        Document document = Configure(test.Create(source), threshold);
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document));
        Assert.Equal(message, diagnostic.GetMessage(CultureInfo.InvariantCulture));
        Assert.Equal(BreakAt(source, breakIndex), diagnostic.Location.SourceSpan);
        Assert.Equal(title, Assert.Single(await test.ActionsAsync(document, diagnostic)).Title);
        await test.VerifyAsync(document, Wrap(after));
    }

    /// <summary>
    /// 2行ずつなら43桁、3行では65桁になる場合に、個別修正は選んだ側だけをまとめます。
    /// </summary>
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task RAW468_重なる候補を一括修正するときは結合後の幅で次の境界を判定する(string newline)
    {
        using CodeFixTest test = new(new InvocationWrapCodeFixProvider(), new InvocationWrapAnalyzer());
        const string first = "123456789, 223456789,";
        const string middle = "323456789, 423456789,";
        const string last = "523456789, 623456789";
        string indent = newline + "    ";
        string source = Wrap("Track(" + indent + first + indent + middle + indent + last + ")");
        Document document = test.Create(source);
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.Equal(2, diagnostics.Length);
        for (int i = 0; i < diagnostics.Length; i++)
        {
            Diagnostic diagnostic = diagnostics[i];
            Assert.Equal(Adjacent, diagnostic.GetMessage(CultureInfo.InvariantCulture));
            Assert.Equal(BreakAt(source, i + 1), diagnostic.Location.SourceSpan);
            var action = Assert.Single(await test.ActionsAsync(document, diagnostic));
            Assert.Equal("前後2行の引数をまとめる", action.Title);
            Document changed = await CodeFixTest.ApplyAsync(document, action);
            Assert.Equal(Expected(i), (await changed.GetTextAsync()).ToString());
            Assert.Empty(await test.AnalyzeAsync(changed));
        }

        Document batch = await test.ApplyAllAsync(document, [diagnostics[1], diagnostics[0], diagnostics[1]]);
        Assert.Equal(Expected(0), (await batch.GetTextAsync()).ToString());
        Assert.Empty(await test.AnalyzeAsync(batch));

        string Expected(int selected) => Wrap(
            "Track(" + indent + first + (selected == 0 ? " " : indent) + middle + (selected == 1 ? " " : indent) + last + ")");
    }

    /// <summary>
    /// 結合後も基準値以下なら、重なる候補を順に適用します。末尾のカンマも含めて32桁です。
    /// </summary>
    [Fact]
    public async Task RAW468_一括修正で収まる範囲まで順にまとめる()
    {
        using CodeFixTest test = new(new InvocationWrapCodeFixProvider(), new InvocationWrapAnalyzer());
        const string before = "Track(\n  123456789,\n  223456789,\n  323456789,\n  423456789,\n  523456789)";
        const string after = "Track(\n  123456789, 223456789, 323456789,\n  423456789, 523456789)";
        await test.VerifyAsync(Configure(test.Create(Wrap(before)), "32"), Wrap(after));
    }

    /// <summary>
    /// 条件付きアクセスの型引数は数え、名前付き引数やチェーンはそのまま保ちます。
    /// </summary>
    [Theory]
    [InlineData("37", "Report<int, int>(before: 1, after: 2)")]
    [InlineData("36", "Report<int, int>(\n  before: 1, after: 2)")]
    public async Task RAW468_ジェネリックのメソッド名を含めて判定する(string threshold, string expected)
    {
        using CodeFixTest test = new(new InvocationWrapCodeFixProvider(), new InvocationWrapAnalyzer());
        const string header = "class C { C Report<T, U>(T before, U after) => this; C M(C other) => other?.";
        const string tail = ".Report<int, int>(1, 2); }";
        Document document = test.Create(header + "Report<int, int>(\n  before: 1,\n  after: 2)" + tail);
        await test.VerifyAsync(Configure(document, threshold), header + expected + tail);
    }

    /// <summary>
    /// 全角文字の端数を引数ごとに丸めず、診断と修正で同じ幅を使います。
    /// </summary>
    [Theory]
    [InlineData(null, "12", "記録(甲, 乙)")]
    [InlineData(null, "11", "記録(\n  甲, 乙)")]
    [InlineData("1.5", "10", "記録(甲, 乙)")]
    [InlineData("1.5", "9", "記録(\n  甲, 乙)")]
    public async Task RAW468_日本語を含む呼び出しの表示幅を比較する(string? fullWidth, string threshold, string expected)
    {
        using CodeFixTest test = new(new InvocationWrapCodeFixProvider(), new InvocationWrapAnalyzer());
        const string header = "class C { void 記録(int 甲, int 乙) => ";
        Document document = test.Create(header + "記録(\n  甲,\n  乙); }");
        await test.VerifyAsync(Configure(document, threshold, fullWidth), header + expected + "; }");
    }

    /// <summary>
    /// 利用先のプロジェクト設定を追加します。
    /// </summary>
    private static Document Configure(Document document, string threshold, string? fullWidth = null)
    {
        string config = $"<Project><RAW468InvocationWrapThreshold>{threshold}</RAW468InvocationWrapThreshold>"
            + $"<RAW456FullWidthCharacterWidth>{fullWidth}</RAW456FullWidthCharacterWidth></Project>";
        return document.Project.AddAdditionalDocument("App.csproj", config, filePath: "App.csproj").Project.GetDocument(document.Id)!;
    }

    /// <summary>
    /// 指定した行の改行コードの範囲を求めます。
    /// </summary>
    private static TextSpan BreakAt(string source, int index)
    {
        TextLine line = SourceText.From(source).Lines[index];
        return TextSpan.FromBounds(line.End, line.EndIncludingLineBreak);
    }

    /// <summary>
    /// 任意の個数の引数で呼び出せるメソッドを定義します。
    /// </summary>
    private static string Wrap(string call) => "class C { void Track(params int[] values) => " + call + "; }";
}
