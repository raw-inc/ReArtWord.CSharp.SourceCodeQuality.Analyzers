using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 入れ子と文字幅、言語版による三項演算子の整列を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW456CodeFixTests
{
    /// <summary>
    /// 個別修正と一括修正の結果を文書全体で比較します。
    /// </summary>
    [Theory]
    [InlineData("a ? b ? 1 : c ? 2 : 3 : 4", "a ? b ? 1\n      : c ? 2\n          : 3\n  : 4")]
    [InlineData("a ? b ? 1 : 2 : c ? 3 : 4", "a ? b ? 1\n      : 2\n  : c ? 3\n      : 4")]
    [InlineData("(a &&\n    b)\n    ?\n        1\n : 2", "(a &&\n    b) ? 1\n       : 2")]
    [InlineData("a?1:2", "a ? 1\n  : 2")]
    public async Task RAW456_修正範囲と再解析結果を確認する(string source, string expected)
    {
        using CodeFixTest test = new(new TernaryLayoutCodeFixProvider(), new TernaryExpressionStyleAnalyzer(), new OperatorSeparatorSpacingAnalyzer());
        await test.VerifyAsync(test.Create("class C { int M(bool a, bool b, bool c) =>\n" + source + "; }"), "class C { int M(bool a, bool b, bool c) =>\n" + expected + "; }");
    }

    /// <summary>
    /// 診断があっても安全に修正できない場合は候補を出しません。
    /// </summary>
    [Theory]
    [InlineData("a ? 1 // keep\n: 0")]
    [InlineData("a /* guard */ ? 1 : 2")]
    public async Task RAW456_自動修正できない場合は候補を出さない(string source)
    {
        using CodeFixTest test = new(new TernaryLayoutCodeFixProvider(), new TernaryExpressionStyleAnalyzer(), new OperatorSeparatorSpacingAnalyzer());
        Document document = test.Create("class C { int M(bool a, bool b, bool c) =>\n" + source + "; }");
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.NotEmpty(diagnostics);
        foreach (Diagnostic item in diagnostics)
        {
            Assert.Empty(await test.ActionsAsync(document, item));
        }
    }

    /// <summary>
    /// プロジェクト設定を優先し、全角文字の合計を最後に切り上げます。
    /// </summary>
    [Theory]
    [InlineData("Ａ𠮷", "1.5", 3)]
    [InlineData("あ漢字", "1.5", 5)]
    [InlineData("ｱ", "2", 1)]
    [InlineData("あ", null, 2)]
    public async Task RAW456_全角と半角の表示桁を揃える(string value, string? width, int columns)
    {
        using CodeFixTest test = new(new TernaryLayoutCodeFixProvider(), new TernaryExpressionStyleAnalyzer());
        string prefix = "class C { int M(string s) =>\r\ns == \"" + value + "\" ";
        Document document = test.Create(prefix + "? 1 : 0; }");
        if (width is not null)
        {
            var project = document.Project.AddAdditionalDocument("Common.props", Config("3"), filePath: "Common.props").Project
                .AddAdditionalDocument("Sample.csproj", Config(width), filePath: "Sample.csproj").Project;
            document = project.GetDocument(document.Id)!;
        }

        await test.VerifyAsync(document, prefix + "? 1\r\n" + new string(' ', 8 + columns) + ": 0; }");

        static string Config(string setting) =>
            $"<Project><RAW456FullWidthCharacterWidth>{setting}</RAW456FullWidthCharacterWidth></Project>";
    }

    /// <summary>
    /// 通常の補間文字列は C# 11 以降、逐語的補間文字列はそれ以前も改行できます。
    /// </summary>
    [Theory]
    [InlineData(LanguageVersion.CSharp10, "$\"", false)]
    [InlineData(LanguageVersion.CSharp10, "$@\"", true)]
    [InlineData(LanguageVersion.CSharp11, "$\"", true)]
    public async Task RAW456_補間文字列の改行可否を守る(LanguageVersion version, string open, bool supported)
    {
        using CodeFixTest test = new(new TernaryLayoutCodeFixProvider(), new TernaryExpressionStyleAnalyzer());
        string first = open + "{(b ";
        const string prefix = "class C { string M(bool b) =>\n";
        const string end = ": 2)}\"; }";
        Document document = test.Create(prefix + first + "? 1 " + end, version);
        if (supported)
        {
            await test.VerifyAsync(document, prefix + first + "? 1\n" + new string(' ', first.Length) + end);
        }
        else
        {
            Assert.Empty(await test.AnalyzeAsync(document));
        }
    }

    /// <summary>
    /// 同じ式の診断をまとめても、条件数に対する診断は残ります。
    /// </summary>
    [Fact]
    public async Task RAW456_改行しても条件数を変えない()
    {
        using CodeFixTest test = new(new TernaryLayoutCodeFixProvider(), new TernaryExpressionStyleAnalyzer(), new OperatorSeparatorSpacingAnalyzer());
        Document before = test.Create("class C { int M(bool b) => b ? 1 : b ? 2 : b ? 3 : b ? 4 : b ? 5 : 6; }");
        var diagnostics = await test.AnalyzeAsync(before);
        Diagnostic limit = Assert.Single(diagnostics, static d => d.Id == "RAW455");
        Document after = await test.ApplyAllAsync(before, [.. diagnostics.Where(static d => d.Id == "RAW456")]);
        Diagnostic remaining = Assert.Single(await test.AnalyzeAsync(after));
        Assert.Equal(limit.Id, remaining.Id);
        Assert.Equal(limit.GetMessage(System.Globalization.CultureInfo.InvariantCulture), remaining.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
    }
}
