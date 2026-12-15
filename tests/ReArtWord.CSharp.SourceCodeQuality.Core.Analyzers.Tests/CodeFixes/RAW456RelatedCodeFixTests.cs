using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// ほかの診断に対する修正で、整列済みの三項演算子がずれないことを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW456RelatedCodeFixTests
{
    /// <summary>
    /// 空白を追加・削除した場合と、条件式自体が変わる場合にコロンを追従させます。
    /// </summary>
    [Theory]
    [InlineData("RAW458", "x<0", "x < 0")]
    [InlineData("RAW457", "x  < 0", "x < 0")]
    [InlineData("RAW459", "System.Math.Max(x,0) < 1", "System.Math.Max(x, 0) < 1")]
    [InlineData("RAW460", "p != null", "p is not null")]
    [InlineData("RAW463", "x is 0 or 1 and < 2", "x is 0 or (1 and < 2)")]
    public async Task RAW456_変更後の疑問符に偽側の入れ子まで揃える(string id, string original, string changed)
    {
        using CodeFixTest test = Create(id);
        await test.VerifyAsync(test.Create(Sample(original)), Sample(changed), fixAll: id != "RAW460");

        static string Sample(string condition)
        {
            string line = "        return " + condition + " ";
            return "class C\n{\n    int M(int x, object p, bool b)\n    {\n" + line + "? 1\n"
                + new string(' ', line.Length) + ": b ? 2\n" + new string(' ', line.Length + 4) + ": 0;\n    }\n}";
        }
    }

    /// <summary>
    /// 同じ行の変更量を合計し、実際の全角幅の設定で表示桁を取り直します。
    /// </summary>
    [Theory]
    [InlineData("1.5", 2)]
    [InlineData("2", 3)]
    public async Task RAW456_複数の空白を一括修正して全角幅を反映する(string width, int extra)
    {
        using CodeFixTest test = Create("RAW458");
        const string header = "class C { int M(int 日本語) =>\r\n";
        const string original = "    日本語+1<5 ";
        const string changed = "    日本語 + 1 < 5 ";
        string source = header + original + "? 1\r\n" + new string(' ', original.Length + extra) + ": 0; }";
        string expected = header + changed + "? 1\r\n" + new string(' ', changed.Length + extra) + ": 0; }";
        Document before = test.Create(source);
        string config = $"<Project><RAW456FullWidthCharacterWidth>{width}</RAW456FullWidthCharacterWidth></Project>";
        Document document = before.Project.AddAdditionalDocument("Sample.csproj", config, filePath: "Sample.csproj").Project.GetDocument(before.Id)!;
        await test.VerifyAsync(document, expected);
    }

    /// <summary>
    /// ブロック本体の改行で疑問符が別の行へ移った場合も、コロンだけを調整します。
    /// </summary>
    [Theory]
    [InlineData("RAW442")]
    [InlineData("RAW452")]
    public async Task RAW456_波括弧の修正による行の移動も反映する(string id)
    {
        using CodeFixTest test = Create(id);
        const string header = "class C\n{\n";
        const string method = "    int M(bool a, bool b)";
        const string end = "    }\n}";
        const string statement = "        if (a) return b ";
        const string changed = "            return b ";
        const string sameLine = method + " { return b ";
        const string brace = "    { return b ";
        string source = id == "RAW442"
            ? header + method + "\n    {\n" + Expr(statement) + "        return 0;\n" + end
            : header + Expr(sameLine) + end;
        string expected = id == "RAW442"
            ? header + method + "\n    {\n        if (a)\n        {\n" + Expr(changed) + "        }\n        return 0;\n" + end
            : header + method + "\n" + Expr(brace) + end;
        await test.VerifyAsync(test.Create(source), expected);

        static string Expr(string prefix) => prefix + "? 1\n" + new string(' ', prefix.Length) + ": 0;\n";
    }

    /// <summary>
    /// 変更が型名に限られる場合も、名称の長さの差だけ表示桁が変わります。
    /// </summary>
    [Fact]
    public async Task RAW456_明示型への変更に合わせる()
    {
        using CodeFixTest test = new(new ExplicitLocalTypeCodeFixProvider(), new VarUsageAnalyzer(), new TernaryExpressionStyleAnalyzer());
        const string start = "class C { long M(bool b)\n{\n";
        const string end = ": 0L;\n    return n;\n} }";
        const string first = "    var n = b ";
        const string second = "    long n = b ";
        Document source = test.Create(start + first + "? 1L\n" + new string(' ', first.Length) + end);
        await test.VerifyAsync(source, start + second + "? 1L\n" + new string(' ', second.Length) + end, fixAll: false);
    }

    /// <summary>
    /// 無効化されている規則の字下げを別の操作で修正しません。
    /// </summary>
    [Theory]
    [InlineData("", "[*.cs]\ndotnet_diagnostic.RAW456.severity = none")]
    [InlineData("#pragma warning disable RAW456\n", null)]
    public async Task RAW456_無効な箇所のコロンは変更しない(string directive, string? config)
    {
        using CodeFixTest test = Create("RAW458");
        string header = directive + "class C { int M(int x) =>\n";
        const string end = " ? 1\n        : 0; }";
        await test.VerifyAsync(test.Create(header + "    x<0" + end, config: config), header + "    x < 0" + end);
    }

    /// <summary>
    /// 既存の違反や無関係な行の式に対しては、新しい整形操作を行いません。
    /// </summary>
    [Fact]
    public async Task RAW456_他の行や整列前の式を変更しない()
    {
        using CodeFixTest test = Create("RAW458");
        const string code = "class C { int M(int x) =>\n    x<0 ? 1 : 0;\nint F(bool b) =>\n    b ? 2\n      : 3; }";
        Document source = test.Create(code);
        Diagnostic spacing = Assert.Single(await test.AnalyzeAsync(source), static d => d.Id == "RAW458");
        Document updated = await test.ApplyAllAsync(source, [spacing]);
        Assert.Equal(code.Replace("x<0", "x < 0", StringComparison.Ordinal), (await updated.GetTextAsync()).ToString());
        Assert.Equal("RAW456", Assert.Single(await test.AnalyzeAsync(updated)).Id);
    }

    /// <summary>
    /// 列を合わせるために識別子以外の編集が必要になる場合は、改名操作を提示しません。
    /// </summary>
    [Theory]
    [InlineData("RAW612", "int item_count = b ")]
    [InlineData("RAW120A", "int _count = true ")]
    [InlineData("RAW120B", "int count = true ")]
    public async Task RAW456_名前以外に変更が必要な改名は提示しない(string id, string declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        using CodeFixTest test = new(new PrivateNameCodeFixProvider(), new NamingConventionAnalyzer(),
            new PrivateFieldNamingAnalyzer(), new TernaryExpressionStyleAnalyzer());
        string source = (id == "RAW612" ? "class C { void M(bool b) {\n" : "class C {\n")
            + declaration + "? 1\n" + new string(' ', declaration.Length) + ": 0;" + (id == "RAW612" ? " } }" : " }");
        string config = $"[*.cs]\ndotnet_diagnostic.{id}.severity = error";
        Document document = test.Create(source, config: config);
        Diagnostic target = Assert.Single(await test.AnalyzeAsync(document));
        Assert.Equal(id, target.Id);
        Assert.Empty(await test.ActionsAsync(document, target));
    }

    /// <summary>
    /// 同じ行にあるメンバーを分割したときは、新しいメンバーの行頭を基準にします。
    /// </summary>
    [Fact]
    public async Task RAW456_メンバーの分割後も整列を維持する()
    {
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new MemberSpacingAnalyzer(), new TernaryExpressionStyleAnalyzer());
        const string start = "class C\n{\n";
        const string before = "    void F() { } int M(bool b) => b ";
        const string moved = "    int M(bool b) => b ";
        const string end = ": 0;\n}";
        string source = start + before + "? 1\n" + new string(' ', before.Length) + end;
        string expected = start + "    void F() { }\n\n" + moved + "? 1\n" + new string(' ', moved.Length) + end;
        await test.VerifyAsync(test.Create(source), expected);
    }

    /// <summary>
    /// 呼び出し先が式の文字列を受け取る場合は、外側の空白を直すために引数の字下げを変更しません。
    /// </summary>
    [Fact]
    public async Task RAW456_引数の文字列を変える修正は見送る()
    {
        using CodeFixTest test = Create("RAW458");
        const string start = "using System.Runtime.CompilerServices;\nclass C\n{\n"
            + "    string Show(int x, [CallerArgumentExpression(\"x\")] string text = \"\") => text;\n";
        const string line = "    string M(bool b)=> Show(b ";
        Document source = test.Create(start + line + "? 1\n" + new string(' ', line.Length) + ": 0);\n}");
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(source));
        Assert.Equal("RAW458", diagnostic.Id);
        Assert.Empty(await test.ActionsAsync(source, diagnostic));
    }

    /// <summary>
    /// RAW456 が無効なら、字下げを変更せず識別子だけを置き換えます。
    /// </summary>
    [Fact]
    public async Task RAW456_無効なら名前だけを変更する()
    {
        using CodeFixTest test = new(new PrivateNameCodeFixProvider(), new NamingConventionAnalyzer(), new TernaryExpressionStyleAnalyzer());
        const string declaration = "    int item_count = b ";
        string source = "class C { int M(bool b) {\n" + declaration + "? 1\n"
            + new string(' ', declaration.Length) + ": 0;\n    return item_count;\n} }";
        Document document = test.Create(source, config: "[*.cs]\ndotnet_diagnostic.RAW456.severity = none");
        await test.VerifyAsync(document, source.Replace("item_count", "itemCount", StringComparison.Ordinal), fixAll: false);
    }

    /// <summary>
    /// 部分宣言の参照先でコロンがずれる場合も、改名操作全体を見送ります。
    /// </summary>
    [Fact]
    public async Task RAW456_別ファイルの参照先でも改名を確認する()
    {
        using CodeFixTest test = new(new PrivateNameCodeFixProvider(), new PrivateFieldNamingAnalyzer(), new TernaryExpressionStyleAnalyzer());
        Document declared = test.Create("partial class C { bool _flag; }", config: "[*.cs]\ndotnet_diagnostic.RAW120A.severity = error");
        const string prefix = "    int M() => _flag ";
        string code = "partial class C\n{\n" + prefix + "? 1\n" + new string(' ', prefix.Length) + ": 0;\n}";
        var other = declared.Project.AddDocument("Other.cs", code, filePath: Path.Combine(Path.GetDirectoryName(declared.FilePath)!, "Other.cs"));
        Document source = other.Project.GetDocument(declared.Id)!;
        Diagnostic item = Assert.Single(await test.AnalyzeAsync(source));
        Assert.Equal("RAW120A", item.Id);
        Assert.Empty(await test.ActionsAsync(source, item));
    }

    /// <summary>
    /// 修正対象の規則と RAW456 の両方を検査します。
    /// </summary>
    private static CodeFixTest Create(string id) => id switch
    {
        "RAW442" => new(new BraceCodeFixProvider(), new ControlFlowStyleAnalyzer(), new TernaryExpressionStyleAnalyzer()),
        "RAW452" => new(new BraceCodeFixProvider(), new BracePlacementAnalyzer(), new TernaryExpressionStyleAnalyzer()),
        "RAW460" => new(new NullPatternCodeFixProvider(), new NullAndStringComparisonAnalyzer(), new TernaryExpressionStyleAnalyzer()),
        "RAW463" => new(new LogicalPatternCodeFixProvider(), new MixedLogicalPatternAnalyzer(), new TernaryExpressionStyleAnalyzer()),
        _ => new(new TokenSpacingCodeFixProvider(), new OperatorSeparatorSpacingAnalyzer(), new TernaryExpressionStyleAnalyzer()),
    };
}
