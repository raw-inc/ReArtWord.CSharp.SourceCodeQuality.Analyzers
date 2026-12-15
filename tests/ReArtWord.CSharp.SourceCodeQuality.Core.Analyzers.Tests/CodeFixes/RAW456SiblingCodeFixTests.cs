using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 先行する三項演算子の修正で同じ行の別の式が移動したときの整列を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW456SiblingCodeFixTests
{
    /// <summary>
    /// 片方だけ違反している場合も、両方を直す場合も、同じ結果に収束します。
    /// </summary>
    [Theory]
    [InlineData(false, "\n")]
    [InlineData(false, "\r\n")]
    [InlineData(true, "\n")]
    [InlineData(true, "\r\n")]
    public async Task RAW456_同じ行の独立した式を一括で整列する(bool both, string newline)
    {
        using CodeFixTest test = Create();
        const string header = "class C\n{\n    int M(bool a, bool b)\n    {\n";
        const string end = ": 3);\n    }\n}";
        const string first = "        return (a ? 1";
        const string second = " + (b ? 2";
        string source = header + first + " : 0)" + second + (both ? " " : "\n" + new string(' ', 32)) + end;
        string expected = header + first + "\n" + new string(' ', 18) + ": 0)" + second + "\n" + new string(' ', 28) + end;
        Document document = test.Create(source.ReplaceLineEndings(newline));
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.Equal(both ? 2 : 1, diagnostics.Length);
        await test.VerifyAsync(document, expected.ReplaceLineEndings(newline));
        Document reversed = await test.ApplyAllAsync(document, [.. diagnostics.Reverse(), diagnostics[0]]);
        Assert.Equal(expected.ReplaceLineEndings(newline), (await reversed.GetTextAsync()).ToString());
    }

    /// <summary>
    /// 後続の式の偽側にある疑問符も、移動したコロンの桁を基準にします。
    /// </summary>
    [Fact]
    public async Task RAW456_別の式に続く入れ子にも桁の変化を反映する()
    {
        using CodeFixTest test = Create();
        const string prefix = "class C { int F(bool a, bool b, bool c) =>\n";
        const string original = "    (a ? 1 : 0) + (b ? 2";
        const string next = ": c ? 3";
        const string end = ": 4); // keep\n}";
        string source = prefix + original + "\n" + new string(' ', 21) + next + "\n" + new string(' ', 25) + end;
        string expected = prefix + "    (a ? 1\n       : 0) + (b ? 2\n" + new string(' ', 17) + next
            + "\n" + new string(' ', 21) + end;
        Document document = test.Create(source);
        Assert.Single(await test.AnalyzeAsync(document));
        await test.VerifyAsync(document, expected);
    }

    /// <summary>
    /// 変更後の行に含まれる文字だけで全角幅を計算し、別の行のコメントと式は保ちます。
    /// </summary>
    [Theory]
    [InlineData("1.5", 2)]
    [InlineData("2", 3)]
    public async Task RAW456_全角幅を合計してから切り上げる(string width, int extra)
    {
        using CodeFixTest test = Create();
        const string header = "class C { int F(bool a, bool 日本語)\n{\n    int n = a ? 1\n              : 0; // keep\n";
        const string left = "    return (a ? 1 : 0) + /* keep */ (日本語 ";
        const string right = "              : 0) + /* keep */ (日本語 ";
        string source = header + left + "? 1\n" + new string(' ', left.Length + extra) + ": n);\n} }";
        string expected = header + "    return (a ? 1\n" + right + "? 1\n" + new string(' ', right.Length + extra) + ": n);\n} }";
        Document initial = test.Create(source);
        string config = $"<Project><RAW456FullWidthCharacterWidth>{width}</RAW456FullWidthCharacterWidth></Project>";
        Document document = initial.Project.AddAdditionalDocument("Sample.csproj", config, filePath: "Sample.csproj").Project.GetDocument(initial.Id)!;
        Assert.Single(await test.AnalyzeAsync(document));
        await test.VerifyAsync(document, expected);
    }

    /// <summary>
    /// 空白規則も一緒に検査し、修正後に別の診断を残さないことを確かめます。
    /// </summary>
    private static CodeFixTest Create() => new(new TernaryLayoutCodeFixProvider(),
        new TernaryExpressionStyleAnalyzer(), new OperatorSeparatorSpacingAnalyzer());
}
