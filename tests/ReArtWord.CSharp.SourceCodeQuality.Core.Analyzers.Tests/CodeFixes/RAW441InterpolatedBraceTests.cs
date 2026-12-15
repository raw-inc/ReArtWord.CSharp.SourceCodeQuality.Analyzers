using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 補間式に改行を挿入できる言語版と文字列の種類を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW441InterpolatedBraceTests
{
    /// <summary>
    /// C# 10 までの通常の補間式では、波括弧の追加と改行のどちらも要求しません。
    /// </summary>
    [Theory]
    [InlineData("RAW441")]
    [InlineData("RAW442")]
    [InlineData("RAW452")]
    public async Task RAW441_通常の補間文字列の中だけを除外する(string id)
    {
        using CodeFixTest test = Create(id);
        string source = Sample(id, "$\"");
        Document before = test.Create(source, LanguageVersion.CSharp10);
        Assert.Empty(await test.AnalyzeAsync(before));
        Assert.Equal("2", await RunAsync(before));
    }

    /// <summary>
    /// 逐語的補間文字列と C# 11 以降の通常の補間文字列は個別・一括ともに修正できます。
    /// </summary>
    [Theory]
    [InlineData("RAW441", LanguageVersion.CSharp10, "$@\"")]
    [InlineData("RAW442", LanguageVersion.CSharp10, "@$\"")]
    [InlineData("RAW452", LanguageVersion.CSharp10, "$@\"")]
    [InlineData("RAW441", LanguageVersion.CSharp11, "$\"")]
    [InlineData("RAW442", LanguageVersion.CSharp11, "$\"")]
    [InlineData("RAW452", LanguageVersion.CSharp11, "$\"")]
    public async Task RAW441_改行できる場合は補間結果を維持して修正する(string id, LanguageVersion version, string start)
    {
        using CodeFixTest test = Create(id);
        Document before = test.Create(Sample(id, start), version);
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(before));
        Assert.Equal(id, diagnostic.Id);
        var action = Assert.Single(await test.ActionsAsync(before, diagnostic));
        Document after = await CodeFixTest.ApplyAsync(before, action);
        Document batch = await test.ApplyAllAsync(before, [diagnostic]);
        Assert.Equal((await after.GetTextAsync()).ToString(), (await batch.GetTextAsync()).ToString());
        Assert.Empty(await test.AnalyzeAsync(after));
        Assert.Equal("2", await RunAsync(before));
        Assert.Equal("2", await RunAsync(after));
    }

    /// <summary>
    /// 旧版の診断が混じっても、通常のコードだけを直し、補間式には改行を挿入しません。
    /// </summary>
    [Theory]
    [InlineData("RAW441", "for (int i = 0; i < 1; i++) n++;")]
    [InlineData("RAW442", "if (n == 1) n++;")]
    [InlineData("RAW452", "if (n == 1) { n++; }")]
    public async Task RAW441_一括修正では改行できない箇所だけを除外する(string id, string statement)
    {
        using CodeFixTest test = Create(id);
        string sample = Sample(id, "$\"");
        string source = sample + "\nclass Other\n{\n    void M(int n)\n    {\n        " + statement + "\n    }\n}";
        Document before = test.Create(source, LanguageVersion.CSharp10);
        Diagnostic normal = Assert.Single(await test.AnalyzeAsync(before));
        Assert.True(normal.Location.SourceSpan.Start > sample.Length);

        Document newer = test.Create(sample, LanguageVersion.CSharp11);
        Diagnostic inString = Assert.Single(await test.AnalyzeAsync(newer));
        SyntaxTree? tree = await before.GetSyntaxTreeAsync();
        Diagnostic stale = Diagnostic.Create(inString.Descriptor, Location.Create(tree!, inString.Location.SourceSpan));
        Assert.Empty(await test.ActionsAsync(before, stale));
        Document updated = await test.ApplyAllAsync(before, [normal, stale]);
        Assert.StartsWith(sample, (await updated.GetTextAsync()).ToString(), StringComparison.Ordinal);
        Assert.Empty(await test.AnalyzeAsync(updated));
        Assert.Equal("2", await RunAsync(updated));
    }

    /// <summary>
    /// 検査する診断に応じてアナライザーを選びます。
    /// </summary>
    private static CodeFixTest Create(string id) => id == "RAW452"
        ? new(new BraceCodeFixProvider(), new BracePlacementAnalyzer())
        : new(new BraceCodeFixProvider(), new ControlFlowStyleAnalyzer());

    /// <summary>
    /// 補間式内のラムダで同じ値を返すサンプルを用意します。
    /// </summary>
    private static string Sample(string id, string start)
    {
        string body = id switch
        {
            "RAW441" => "int n = 1; for (int i = 0; i < 1; i++) n++; return n;",
            "RAW442" => "int n = 1; if (n == 1) n++; return n;",
            _ => "return 2;",
        };
        return "public class C\n{\n    public static string Run() => " + start
            + "{((System.Func<int>)(() => { " + body + " }))()}\";\n}";
    }

    /// <summary>
    /// 実際にコンパイルし、補間結果を取り出します。
    /// </summary>
    private static async Task<string> RunAsync(Document document)
    {
        Compilation? compilation = await document.Project.GetCompilationAsync();
        using MemoryStream stream = new();
        Assert.True(compilation!.Emit(stream).Success);
        return System.Reflection.Assembly.Load(stream.ToArray()).GetType("C")!.GetMethod("Run")!.CreateDelegate<Func<string>>()();
    }
}
