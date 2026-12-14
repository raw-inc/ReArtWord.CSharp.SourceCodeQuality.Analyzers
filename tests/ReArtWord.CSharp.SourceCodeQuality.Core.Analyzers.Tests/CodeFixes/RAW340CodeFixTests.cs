using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// null ガードの適用条件と変更前後の例外の情報を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW340CodeFixTests
{
    /// <summary>
    /// 個別に修正し、変更後の文書全体と診断を確認します。
    /// </summary>
    [Theory]
    [InlineData("if (x is null)\n{\n    throw new ArgumentNullException(nameof(x));\n}", "ArgumentNullException.ThrowIfNull(x, nameof(x));")]
    [InlineData("if (null == x) throw new System.ArgumentNullException(nameof(x));", "System.ArgumentNullException.ThrowIfNull(x, nameof(x));")]
    [InlineData("if (x == null) throw new ArgumentNullException(nameof(x)); // keep\n", "ArgumentNullException.ThrowIfNull(x, nameof(x)); // keep\n")]
    public async Task RAW340_修正範囲と再解析結果を確認する(string source, string expected)
    {
        using CodeFixTest test = new(new ArgumentNullGuardCodeFixProvider(), new ArgumentGuardClauseAnalyzer());
        await test.VerifyAsync(Create(test, "using System; class C { object P => null; void M(object x, object y) { " + source + " } }"), "using System; class C { object P => null; void M(object x, object y) { " + expected + " } }", fixAll: false);
    }

    /// <summary>
    /// 診断があっても安全に修正できない場合は候補を出しません。
    /// </summary>
    [Theory]
    [InlineData("if (x is null || y is null) throw new ArgumentNullException(nameof(x));")]
    [InlineData("if (x is null) throw new ArgumentNullException(nameof(y));")]
    [InlineData("if (x is null) throw new ArgumentNullException(\"x\");")]
    [InlineData("if (x is null) throw new ArgumentNullException(nameof(x), \"reason\");")]
    [InlineData("if (x is null) throw new ArgumentNullException(\"message\", new Exception());")]
    [InlineData("if (x is null) { M(x, y); throw new ArgumentNullException(nameof(x)); }")]
    [InlineData("if (x is null) throw new ArgumentNullException(nameof(x)); else return;")]
    [InlineData("if (P is null) throw new ArgumentNullException(nameof(P));")]
    [InlineData("y = x ?? throw new ArgumentNullException(nameof(x));")]
    [InlineData("if (x is null) { /* reason */ throw new ArgumentNullException(nameof(x)); }")]
    public async Task RAW340_自動修正できない場合は候補を出さない(string source)
    {
        using CodeFixTest test = new(new ArgumentNullGuardCodeFixProvider(), new ArgumentGuardClauseAnalyzer());
        Document document = Create(test, "using System; class C { object P => null; void M(object x, object y) { " + source + " } }");
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.NotEmpty(diagnostics);
        foreach (Diagnostic item in diagnostics)
        {
            Assert.Empty(await test.ActionsAsync(document, item));
        }
    }

    /// <summary>
    /// 独自の等値演算子と参照渡し引数を除外します。
    /// </summary>
    [Theory]
    [InlineData("C x", "x == null")]
    [InlineData("ref object x", "x is null")]
    [InlineData("int? x", "x is null")]
    public async Task RAW340_単純な参照型の値渡しに限定する(string declaration, string condition)
    {
        using CodeFixTest test = new(new ArgumentNullGuardCodeFixProvider(), new ArgumentGuardClauseAnalyzer());
        string source = "using System; class C { public static bool operator ==(C x, C y) => true;"
            + " public static bool operator !=(C x, C y) => false; void M(" + declaration + ") { if ("
            + condition + ") throw new ArgumentNullException(nameof(x)); } }";
        Document document = Create(test, source);
        Assert.Empty(await test.ActionsAsync(document, Assert.Single(await test.AnalyzeAsync(document))));
    }

    /// <summary>
    /// null のときの例外型・ParamName と、後続処理の実行回数を両方のコードで確かめます。
    /// </summary>
    [Fact]
    public async Task RAW340_例外情報と後続処理を維持する()
    {
        ArgumentNullGuardCodeFixProvider provider = new();
        Assert.Null(provider.GetFixAllProvider());
        using CodeFixTest test = new(provider, new ArgumentGuardClauseAnalyzer());
        Document before = Create(test, """
            using System;
            public class C
            {
                static int count;
                public static int Run(object value)
                {
                    if (value is null)
                    {
                        throw new ArgumentNullException(nameof(value));
                    }
                    return ++count;
                }
            }
            """);
        var action = Assert.Single(await test.ActionsAsync(before, Assert.Single(await test.AnalyzeAsync(before))));
        Document after = await CodeFixTest.ApplyAsync(before, action);
        Assert.Empty(await test.AnalyzeAsync(after));
        foreach (Document document in new[] { before, after })
        {
            Compilation? compilation = await document.Project.GetCompilationAsync();
            using MemoryStream stream = new();
            Assert.True(compilation!.Emit(stream).Success);
            var run = System.Reflection.Assembly.Load(stream.ToArray()).GetType("C")!.GetMethod("Run")!.CreateDelegate<Func<object?, int>>();
            var error = Assert.Throws<ArgumentNullException>(() => run(null));
            Assert.Equal("value", error.ParamName);
            Assert.Equal(1, run(new object()));
        }

        var oldOptions = new CSharpParseOptions(preprocessorSymbols: ["NET5_0"]);
        Document old = before.Project.WithParseOptions(oldOptions).GetDocument(before.Id)!;
        Assert.Empty(await test.AnalyzeAsync(old));
    }

    /// <summary>
    /// ThrowIfNull を利用できる対象フレームワークを指定します。
    /// </summary>
    private static Document Create(CodeFixTest test, string source)
    {
        Document document = test.Create(source);
        var options = new CSharpParseOptions(preprocessorSymbols: ["NET6_0_OR_GREATER"]);
        return document.Project.WithParseOptions(options).GetDocument(document.Id)!;
    }
}
