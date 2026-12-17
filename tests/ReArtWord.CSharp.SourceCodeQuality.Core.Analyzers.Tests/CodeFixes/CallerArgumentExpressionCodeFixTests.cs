using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 呼び出し先が式の文字列を受け取る場合と、明示的な引数を渡す場合を比較します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class CallerArgumentExpressionCodeFixTests
{
    /// <summary>
    /// 文字列を省略した呼び出しだけを保護し、明示した場合の修正後も戻り値を確認します。
    /// </summary>
    [Theory]
    [InlineData("RAW457", "int", "a  + b")]
    [InlineData("RAW458", "int", "a+b")]
    [InlineData("RAW459", "int", "System.Math.Max(a,b)")]
    [InlineData("RAW468", "int", "System.Math.Max(\n  a,\n  b)")]
    [InlineData("RAW454", "int", "a\t+ b")]
    [InlineData("RAW456", "int", "a < b ? a : b")]
    [InlineData("RAW463", "bool", "a is 0 or 1 and < 2")]
    [InlineData("RAW441", "Action<int>", "x => { while (x < 1) x++; }")]
    [InlineData("RAW442", "Action<int>", "x => { if (x < 1) x++; }")]
    [InlineData("RAW452", "Func<int>", "() => { return a; }")]
    [InlineData("RAW401", "Func<int>", "() =>\n        {\n            int n = 1;\n            // note\n            return n;\n        }")]
    [InlineData("RAW402", "Func<int>", "() =>\n        {\n\n            // note\n            return 1;\n        }")]
    [InlineData("RAW431", "Func<int>", "() =>\n        {\n\n\n            return 1;\n        }")]
    [InlineData("RAW340", "Action<object>", "x => { if (x is null) throw new ArgumentNullException(nameof(x)); }")]
    public async Task CallerArgumentExpression_省略された文字列に影響する場合だけ修正しない(string id, string type, string expression)
    {
        using CodeFixTest test = Create(id);
        const string prefix = """
            using System;
            using System.Runtime.CompilerServices;
            public class C
            {
                static string Show<T>(T value, [CallerArgumentExpression("value")] string text = "") => text;
            """;
        string Method(string name, string extra) => $$"""

                public static string {{name}}()
                {
                    int a = 1, b = 2;
                    return Show<{{type}}>({{expression}}{{extra}});
                }
            """;

        const string argument = ", \"fixed\"";
        string method = Method("Run", "");
        Document captured = Sample(test, prefix + method + "\n}");
        var reported = await test.AnalyzeAsync(captured);
        Diagnostic target = Assert.Single(reported, d => d.Id == id);
        Assert.Equal(expression, await RunAsync(captured));
        Assert.Empty(await test.ActionsAsync(captured, target));

        Document explicitText = Sample(test, prefix + Method("Run", argument) + "\n}");
        Diagnostic safe = Assert.Single(await test.AnalyzeAsync(explicitText), d => d.Id == id);
        var action = Assert.Single(await test.ActionsAsync(explicitText, safe));
        Document updated = await CodeFixTest.ApplyAsync(explicitText, action);
        Assert.DoesNotContain(await test.AnalyzeAsync(updated), d => d.Id == id);
        Assert.Equal("fixed", await RunAsync(updated));

        if (id != "RAW340")
        {
            string safeMethod = Method("Safe", argument);
            Document mixed = Sample(test, prefix + safeMethod + method + "\n}");
            var diagnostics = (await test.AnalyzeAsync(mixed)).Where(d => d.Id == id).ToImmutableArray();
            Assert.Equal(2, diagnostics.Length);
            Document batch = await test.ApplyAllAsync(mixed, diagnostics);
            Assert.Equal(expression, await RunAsync(batch));
            Diagnostic remaining = Assert.Single(await test.AnalyzeAsync(batch), d => d.Id == id);
            Assert.Empty(await test.ActionsAsync(batch, remaining));
        }
    }

    /// <summary>
    /// out var の型が同じでも、式として取得される綴りを変えません。
    /// </summary>
    [Theory]
    [InlineData("RAW420")]
    [InlineData("RAW421")]
    public async Task CallerArgumentExpression_out引数の型を明示しない(string id)
    {
        using CodeFixTest test = new(new ExplicitLocalTypeCodeFixProvider(), new VarUsageAnalyzer());
        Document document = test.Create("""
            using System.Runtime.CompilerServices;
            public class C
            {
                static string Show(out int n, [CallerArgumentExpression("n")] string text = "")
                {
                    n = 1;
                    return text;
                }

                public static string Run() => Show(out var value);
            }
            """);
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document), d => d.Id == id);
        Assert.Equal("var value", await RunAsync(document));
        Assert.Empty(await test.ActionsAsync(document, diagnostic));
    }

    /// <summary>
    /// 名前付き引数、入れ子、別の引数、明示した文字列が混在しても、安全な箇所だけを一括修正します。
    /// </summary>
    [Fact]
    public async Task CallerArgumentExpression_文書内で引数ごとに判定する()
    {
        using CodeFixTest test = Create("RAW458");
        const string source = """
            using System.Runtime.CompilerServices;
            public class C
            {
                static int Pass(int n) => n;
                static string Show(int n, int other = 0, [CallerArgumentExpression("n")] string text = "") => text;

                public static string Run()
                {
                    int x = 1+2;
                    return Show(other: x+1, n: Pass(x+2)) + Show(3+4, text: "fixed");
                }
            }
            """;
        Document before = test.Create(source);
        var diagnostics = await test.AnalyzeAsync(before);
        Assert.Equal(4, diagnostics.Length);
        Assert.Empty(await test.ActionsAsync(before, diagnostics[2]));
        Document after = await test.ApplyAllAsync(before, diagnostics);
        string expected = source.Replace("1+2", "1 + 2", StringComparison.Ordinal)
            .Replace("x+1", "x + 1", StringComparison.Ordinal).Replace("3+4", "3 + 4", StringComparison.Ordinal);
        Assert.Equal(expected, (await after.GetTextAsync()).ToString());
        Assert.Equal("Pass(x+2)fixed", await RunAsync(before));
        Assert.Equal("Pass(x+2)fixed", await RunAsync(after));
        var remaining = Assert.Single(await test.AnalyzeAsync(after));
        Assert.Empty(await test.ActionsAsync(after, remaining));
    }

    /// <summary>
    /// 引数リストの区切りは式に含まれないため、取得する文字列を保ったまま修正できます。
    /// </summary>
    [Fact]
    public async Task CallerArgumentExpression_引数の境界にあるカンマは整形できる()
    {
        using CodeFixTest test = Create("RAW459");
        Document source = test.Create("""
            using System.Runtime.CompilerServices;
            public class C
            {
                static string Show(int x, int y, [CallerArgumentExpression("x")] string text = "") => text;
                public static string Run() => Show(1,2);
            }
            """);
        Document changed = await test.ApplyAllAsync(source, await test.AnalyzeAsync(source));
        Assert.Empty(await test.AnalyzeAsync(changed));
        Assert.Equal("1", await RunAsync(source));
        Assert.Equal("1", await RunAsync(changed));
    }

    /// <summary>
    /// オブジェクトの生成やインデクサーへの引数も、実際に選ばれた呼び出し先を確認します。
    /// </summary>
    [Theory]
    [InlineData("new C(1+2).Value")]
    [InlineData("new C(1)[1+2]")]
    public async Task CallerArgumentExpression_メソッド以外の引数も保護する(string expression)
    {
        using CodeFixTest test = Create("RAW458");
        Document source = test.Create($$"""
            using System.Runtime.CompilerServices;
            public class C
            {
                string Value;
                C(int n, [CallerArgumentExpression("n")] string text = "") => Value = text;
                string this[int n, [CallerArgumentExpression("n")] string text = ""] => text;
                public static string Run() => {{expression}};
            }
            """);
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(source));
        Assert.Empty(await test.ActionsAsync(source, diagnostic));
        Assert.Equal("1+2", await RunAsync(source));
    }

    /// <summary>
    /// 拡張メソッドのレシーバーも、式の取得対象となる引数です。
    /// </summary>
    [Theory]
    [InlineData("RAW451", "x > 0")]
    [InlineData("RAW460", "p != null")]
    [InlineData("RAW458", "x+1")]
    [InlineData("RAW468", "System.Math.Abs(\n  x)")]
    public async Task CallerArgumentExpression_拡張メソッドの呼び出し元を変更しない(string id, string value)
    {
        using CodeFixTest test = Create(id);
        Document document = test.Create($$"""
            using System.Runtime.CompilerServices;
            public static class C
            {
                static string Show<T>(this T n, [CallerArgumentExpression("n")] string text = "") => text;
                public static string Run() { int x = 1; object p = null; return ({{value}}).Show(); }
            }
            """);
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document), d => d.Id == id);
        Assert.Equal(value, await RunAsync(document));
        Assert.Empty(await test.ActionsAsync(document, diagnostic));
    }

    /// <summary>
    /// 入れ子の三項演算子をまとめて直す場合も、引数の式は保護します。
    /// </summary>
    [Fact]
    public async Task CallerArgumentExpression_外側の整列で引数の式を変更しない()
    {
        using CodeFixTest test = Create("RAW456");
        Document document = test.Create("""
            using System.Runtime.CompilerServices;
            public class C
            {
                static string Show(int n, [CallerArgumentExpression("n")] string text = "") => text;
                public static string Run() => true ? Show(false ? 1 : 2) : "";
            }
            """);
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.Equal(2, diagnostics.Length);
        Assert.Empty(await test.ActionsAsync(document, diagnostics[1]));
        var updated = await test.ApplyAllAsync(document, diagnostics);
        Assert.Equal("false ? 1 : 2", await RunAsync(updated));
        Assert.Single(await test.AnalyzeAsync(updated));
    }

    /// <summary>
    /// 実際の規則とその修正プロバイダーを組み合わせます。
    /// </summary>
    private static CodeFixTest Create(string id) => id switch
    {
        "RAW454" => new(new WhitespaceTabCodeFixProvider(), new WhitespaceTabAnalyzer()),
        "RAW456" => new(new TernaryLayoutCodeFixProvider(), new TernaryExpressionStyleAnalyzer()),
        "RAW468" => new(new InvocationWrapCodeFixProvider(), new InvocationWrapAnalyzer()),
        "RAW463" => new(new LogicalPatternCodeFixProvider(), new MixedLogicalPatternAnalyzer()),
        "RAW441" or "RAW442" => new(new BraceCodeFixProvider(), new ControlFlowStyleAnalyzer()),
        "RAW452" => new(new BraceCodeFixProvider(), new BracePlacementAnalyzer()),
        "RAW401" or "RAW402" => new(new BlankLineCodeFixProvider(), new CommentSpacingAnalyzer()),
        "RAW431" => new(new BlankLineCodeFixProvider(), new ExecutableBlankLineAnalyzer()),
        "RAW340" => new(new ArgumentNullGuardCodeFixProvider(), new ArgumentGuardClauseAnalyzer()),
        "RAW451" => new(new ComparisonDirectionCodeFixProvider(), new ControlFlowStyleAnalyzer()),
        "RAW460" => new(new NullPatternCodeFixProvider(), new NullAndStringComparisonAnalyzer()),
        _ => new(new TokenSpacingCodeFixProvider(), new OperatorSeparatorSpacingAnalyzer()),
    };

    /// <summary>
    /// ThrowIfNull を参照できるフレームワークを指定します。
    /// </summary>
    private static Document Sample(CodeFixTest test, string source)
    {
        Document document = test.Create(source);
        var options = new CSharpParseOptions(preprocessorSymbols: ["NET6_0_OR_GREATER"]);
        return document.Project.WithParseOptions(options).GetDocument(document.Id)!;
    }

    /// <summary>
    /// コンパイルしたコードを実行し、呼び出し先が受け取った文字列を返します。
    /// </summary>
    private static async Task<string> RunAsync(Document document)
    {
        Compilation? compilation = await document.Project.GetCompilationAsync();
        using MemoryStream stream = new();
        Assert.True(compilation!.Emit(stream).Success);
        return System.Reflection.Assembly.Load(stream.ToArray()).GetType("C")!.GetMethod("Run")!.CreateDelegate<Func<string>>()();
    }
}
