using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 数値比較の評価順と型変換を保てる場合だけ修正することを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW451CodeFixTests
{
    /// <summary>
    /// 個別修正と一括修正の結果を文書全体で比較します。
    /// </summary>
    [Theory]
    [InlineData("int n = a; return n >= 10;", "int n = a; return 10 <= n;")]
    [InlineData("return a > -1 && b >= a;", "return -1 < a && a <= b;")]
    [InlineData("return (a) > (b); // end\n", "return (b) < (a); // end\n")]
    [InlineData("return a>=0 && b>0L;", "return 0<=a && 0L<b;")]
    public async Task RAW451_修正範囲と再解析結果を確認する(string source, string expected)
    {
        using CodeFixTest test = new(new ComparisonDirectionCodeFixProvider(), new ControlFlowStyleAnalyzer());
        await test.VerifyAsync(test.Create("class C { static volatile int f; static int P => 1; static int Read() => 2; bool M(int a, long b) { " + source + " } }"), "class C { static volatile int f; static int P => 1; static int Read() => 2; bool M(int a, long b) { " + expected + " } }");
    }

    /// <summary>
    /// 診断があっても安全に修正できない場合は候補を出しません。
    /// </summary>
    [Theory]
    [InlineData("return Read() > Read();")]
    [InlineData("return P > a;")]
    [InlineData("return a++ > b;")]
    [InlineData("return f > a;")]
    [InlineData("return (a = 1) > b;")]
    [InlineData("return a /* limit */ > b;")]
    [InlineData("int[] xs = { a }; return xs[0] > 0;")]
    [InlineData("dynamic d = a; return d > b;")]
    [InlineData("System.Func<bool> f = () => a > b; return f();")]
    [InlineData("return System.DateTime.Now > System.DateTime.MinValue;")]
    [InlineData("int? n = a; return n > 1;")]
    public async Task RAW451_自動修正できない場合は候補を出さない(string source)
    {
        using CodeFixTest test = new(new ComparisonDirectionCodeFixProvider(), new ControlFlowStyleAnalyzer());
        Document document = test.Create("class C { static volatile int f; static int P => 1; static int Read() => 2; bool M(int a, long b) { " + source + " } }");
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
    [InlineData("return a is > 0;")]
    public async Task RAW451_対象外の記述は検出しない(string source)
    {
        using CodeFixTest test = new(new ComparisonDirectionCodeFixProvider(), new ControlFlowStyleAnalyzer());
        Assert.Empty(await test.AnalyzeAsync(test.Create("class C { static volatile int f; static int P => 1; static int Read() => 2; bool M(int a, long b) { " + source + " } }")));
    }

    /// <summary>
    /// 数値への暗黙変換に処理がある場合は、組み込みの比較でも左右を動かしません。
    /// </summary>
    [Fact]
    public async Task RAW451_独自の変換を実行する式は除外する()
    {
        using CodeFixTest test = new(new ComparisonDirectionCodeFixProvider(), new ControlFlowStyleAnalyzer());
        Document document = test.Create("class C { public static implicit operator int(C c) => 1; bool M(C c) => c > 0; }");
        Assert.Empty(await test.ActionsAsync(document, Assert.Single(await test.AnalyzeAsync(document))));
    }

    /// <summary>
    /// 等号の有無と境界の両側で評価結果を比較します。
    /// </summary>
    [Theory]
    [InlineData(">")]
    [InlineData(">=")]
    public async Task RAW451_等値境界で結果を維持する(string op)
    {
        using CodeFixTest test = new(new ComparisonDirectionCodeFixProvider(), new ControlFlowStyleAnalyzer());
        Document original = test.Create($"public class C {{ public static bool M(int a) => a {op} 10; }}");
        Document updated = await test.ApplyAllAsync(original, await test.AnalyzeAsync(original));
        foreach (Document document in new[] { original, updated })
        {
            Compilation? compilation = await document.Project.GetCompilationAsync();
            using MemoryStream stream = new();
            Assert.True(compilation!.Emit(stream).Success);
            var compare = System.Reflection.Assembly.Load(stream.ToArray()).GetType("C")!.GetMethod("M")!.CreateDelegate<Func<int, bool>>();
            Assert.False(compare(9));
            Assert.Equal(op == ">=", compare(10));
            Assert.True(compare(11));
        }
    }

    /// <summary>
    /// 式ツリーに記録される比較の種類を変更しません。
    /// </summary>
    [Fact]
    public async Task RAW451_式ツリーの比較は変更しない()
    {
        using CodeFixTest test = new(new ComparisonDirectionCodeFixProvider(), new ControlFlowStyleAnalyzer());
        Document source = test.Create("class C { System.Linq.Expressions.Expression<System.Func<int, bool>> F = n => n > 1; }");
        Document document = source.Project
            .AddMetadataReference(MetadataReference.CreateFromFile(typeof(System.Linq.Expressions.Expression).Assembly.Location))
            .AddMetadataReference(MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Runtime").Location))
            .GetDocument(source.Id)!;
        Assert.Empty(await test.ActionsAsync(document, Assert.Single(await test.AnalyzeAsync(document))));
    }
}
