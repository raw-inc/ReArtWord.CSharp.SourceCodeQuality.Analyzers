using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 論理パターンの括弧と、階層の上限を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW463CodeFixTests
{
    /// <summary>
    /// 個別修正と一括修正の結果を文書全体で比較します。
    /// </summary>
    [Theory]
    [InlineData("0 or 10 and < 20", "0 or (10 and < 20)")]
    [InlineData("not 0 and < 5 or 10 and < 20", "(not 0 and < 5) or (10 and < 20)")]
    [InlineData("0 or 10 /* keep */ and < 20 and not 12", "0 or (10 /* keep */ and < 20 and not 12)")]
    [InlineData("not (0 or 10 and < 20)", "not (0 or (10 and < 20))")]
    [InlineData("(0 and < 1) or 10 and < 20", "(0 and < 1) or (10 and < 20)")]
    public async Task RAW463_修正範囲と再解析結果を確認する(string source, string expected)
    {
        using CodeFixTest test = new(new LogicalPatternCodeFixProvider(), new MixedLogicalPatternAnalyzer(), new LogicalPatternDepthAnalyzer());
        await test.VerifyAsync(test.Create("class C { bool F(int n) => n is " + source + "; }"), "class C { bool F(int n) => n is " + expected + "; }");
    }

    /// <summary>
    /// 診断があっても安全に修正できない場合は候補を出しません。
    /// </summary>
    [Theory]
    [InlineData("0 or (10 or (20 or 30 and < 31))")]
    [InlineData("0 or ((10 or 20) and < 30) and not 5")]
    public async Task RAW463_自動修正できない場合は候補を出さない(string source)
    {
        using CodeFixTest test = new(new LogicalPatternCodeFixProvider(), new MixedLogicalPatternAnalyzer(), new LogicalPatternDepthAnalyzer());
        Document document = test.Create("class C { bool F(int n) => n is " + source + "; }");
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
    [InlineData("0 or (10 and < 20)")]
    [InlineData("not 0 and < 5")]
    public async Task RAW463_対象外の記述は検出しない(string source)
    {
        using CodeFixTest test = new(new LogicalPatternCodeFixProvider(), new MixedLogicalPatternAnalyzer(), new LogicalPatternDepthAnalyzer());
        Assert.Empty(await test.AnalyzeAsync(test.Create("class C { bool F(int n) => n is " + source + "; }")));
    }

    /// <summary>
    /// switch 文と switch 式でも条件を並べ替えず、評価結果を比較します。
    /// </summary>
    [Theory]
    [InlineData("=> n switch { 0 or 10 and < 20 => true, _ => false };")]
    [InlineData("{ switch (n) { case 0 or 10 and < 20: return true; default: return false; } }")]
    [InlineData("=> n is 0 or 10 and < 20;")]
    public async Task RAW463_判定結果を維持する(string body)
    {
        using CodeFixTest test = new(new LogicalPatternCodeFixProvider(), new MixedLogicalPatternAnalyzer(), new LogicalPatternDepthAnalyzer());
        Document before = test.Create("public class C { public static bool F(int n) " + body + " }");
        Document after = await test.ApplyAllAsync(before, await test.AnalyzeAsync(before));
        Assert.Empty(await test.AnalyzeAsync(after));
        foreach (Document document in new[] { before, after })
        {
            Compilation? compilation = await document.Project.GetCompilationAsync();
            using MemoryStream stream = new();
            Assert.True(compilation!.Emit(stream).Success);
            var match = System.Reflection.Assembly.Load(stream.ToArray()).GetType("C")!.GetMethod("F")!.CreateDelegate<Func<int, bool>>();
            foreach (int n in new[] { -1, 0, 1, 10, 19, 20 })
            {
                Assert.Equal(n is 0 or 10, match(n));
            }
        }
    }

    /// <summary>
    /// 比較の向きを変更せず、RAW462 の診断を残します。
    /// </summary>
    [Fact]
    public async Task RAW463_関係パターンを変更しない()
    {
        using CodeFixTest test = new(new LogicalPatternCodeFixProvider(), new MixedLogicalPatternAnalyzer(), new RelationalPatternDirectionAnalyzer());
        Document before = test.Create("class C { bool M(int n) => n is 0 or > 5 and < 10; }");
        var diagnostics = await test.AnalyzeAsync(before);
        Assert.Contains(diagnostics, static d => d.Id == "RAW462");
        Document after = await test.ApplyAllAsync(before, [Assert.Single(diagnostics, static d => d.Id == "RAW463")]);
        Assert.Equal("RAW462", Assert.Single(await test.AnalyzeAsync(after)).Id);
        Assert.Equal("class C { bool M(int n) => n is 0 or (> 5 and < 10); }", (await after.GetTextAsync()).ToString());
    }

    /// <summary>
    /// 条件に括弧を追加した分だけコロンを移動し、偽側に続く条件にも反映します。
    /// </summary>
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task RAW463_三項演算子の整列を保つ(string newline)
    {
        using CodeFixTest test = new(new LogicalPatternCodeFixProvider(), new MixedLogicalPatternAnalyzer(), new TernaryExpressionStyleAnalyzer());
        string header = "class C { int M(int n, bool b) =>" + newline;
        string first = "    n is 0 or 2 and < 4 ";
        string grouped = "    n is 0 or (2 and < 4) ";
        string source = header + first + "? 1" + newline + new string(' ', first.Length)
            + ": b ? 2" + newline + new string(' ', first.Length + 4) + ": 3; }";
        string expected = header + grouped + "? 1" + newline + new string(' ', grouped.Length)
            + ": b ? 2" + newline + new string(' ', grouped.Length + 4) + ": 3; }";
        await test.VerifyAsync(test.Create(source), expected);
    }
}
