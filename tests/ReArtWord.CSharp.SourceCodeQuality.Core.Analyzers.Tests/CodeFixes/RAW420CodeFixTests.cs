using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 明示型への変更後も変数の型と呼び出し先が変わらないことを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW420CodeFixTests
{
    /// <summary>
    /// 個別に修正し、変更後の文書全体と診断を確認します。
    /// </summary>
    [Theory]
    [InlineData("class C { int M() { var n = M(); return n; } }", "class C { int M() { int n = M(); return n; } }")]
    [InlineData("class C { void M() { var i = 1; } }", "class C { void M() { int i = 1; } }")]
    [InlineData("class C { void M() { for (var i = 1; i < 3; i++) { } } }", "class C { void M() { for (int i = 1; i < 3; i++) { } } }")]
    [InlineData("class C { void M(int[] a) { foreach (var x in a) { } } }", "class C { void M(int[] a) { foreach (int x in a) { } } }")]
    [InlineData("class C { void F<T>(T x, out T y) => y = x; void F(string s, out string y) => y = s; void M() { F(1, out var n); } }", "class C { void F<T>(T x, out T y) => y = x; void F(string s, out string y) => y = s; void M() { F(1, out int n); } }")]
    [InlineData("class C { void M(string s) { int.TryParse(s, out var n); } }", "class C { void M(string s) { int.TryParse(s, out int n); } }")]
    [InlineData("class C { void M(System.IDisposable d) { using (var s = d) { } } }", "class C { void M(System.IDisposable d) { using (System.IDisposable s = d) { } } }")]
    [InlineData("class C { void M<T>((T key, int n) pair) { var local = pair; } }", "class C { void M<T>((T key, int n) pair) { (T key, int n) local = pair; } }")]
    [InlineData("#nullable enable\nclass C { void M(string? s) { var x = s; } }", "#nullable enable\nclass C { void M(string? s) { string? x = s; } }")]
    [InlineData("using X = System.Collections.Generic.List<int>; class C { void M(X a) { var x = a; } }", "using X = System.Collections.Generic.List<int>; class C { void M(X a) { X x = a; } }")]
    [InlineData("class C { class Task { } void M(System.Threading.Tasks.Task t) { var x = t; } }", "class C { class Task { } void M(System.Threading.Tasks.Task t) { System.Threading.Tasks.Task x = t; } }")]
    public async Task RAW420_修正範囲と再解析結果を確認する(string source, string expected)
    {
        using CodeFixTest test = new(new ExplicitLocalTypeCodeFixProvider(), new VarUsageAnalyzer());
        await test.VerifyAsync(test.Create(source), expected, fixAll: false);
    }

    /// <summary>
    /// 診断があっても安全に修正できない場合は候補を出しません。
    /// </summary>
    [Theory]
    [InlineData("class C { void M() { foreach (var a in new[] { new { Key = 1 } }) { } } }")]
    [InlineData("class var { } class C { void M(var value) { var local = value; } }")]
    public async Task RAW420_自動修正できない場合は候補を出さない(string source)
    {
        using CodeFixTest test = new(new ExplicitLocalTypeCodeFixProvider(), new VarUsageAnalyzer());
        Document document = test.Create(source);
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
    [InlineData("class C { void M() { var x = new { N = 1 }; } }")]
    [InlineData("class C { void M(ref int i) { ref var x = ref i; } }")]
    public async Task RAW420_対象外の記述は検出しない(string source)
    {
        using CodeFixTest test = new(new ExplicitLocalTypeCodeFixProvider(), new VarUsageAnalyzer());
        Assert.Empty(await test.AnalyzeAsync(test.Create(source)));
    }

    /// <summary>
    /// 診断が2件出たときも操作は1つで、どちらかを無効にしても同じ型を使います。
    /// </summary>
    [Theory]
    [InlineData("RAW420", 1)]
    [InlineData("RAW421", 1)]
    [InlineData("none", 2)]
    public async Task RAW421_同じ宣言の操作をまとめる(string disabled, int count)
    {
        using CodeFixTest test = new(new ExplicitLocalTypeCodeFixProvider(), new VarUsageAnalyzer());
        string config = $"[*.cs]\ndotnet_diagnostic.{disabled}.severity = none";
        Document document = test.Create("class C { int M() { var n = M(); return n; } }", config: config);
        Assert.Equal(count, (await test.AnalyzeAsync(document)).Length);
        await test.VerifyAsync(document, "class C { int M() { int n = M(); return n; } }", fixAll: false);
    }
}
