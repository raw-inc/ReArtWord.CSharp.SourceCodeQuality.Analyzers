using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using System.Linq.Expressions;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// クエリ構文が式ツリーに変換される場合の比較演算子の修正範囲を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW451QueryCodeFixTests
{
    /// <summary>
    /// 同じ式ツリーになるメソッド構文とクエリ構文で、診断だけを残します。
    /// </summary>
    [Theory]
    [InlineData("from x in items where x > 0 select x")]
    [InlineData("from x in items where x >= 1 select x")]
    [InlineData("from x in items where x != 0 && x > -1 select x")]
    [InlineData("from x in items select x > 0")]
    [InlineData("items.Where(x => x > 0)")]
    public async Task RAW451_式ツリー内の比較は書き換えない(string query)
    {
        using CodeFixTest test = new(new ComparisonDirectionCodeFixProvider(), new ControlFlowStyleAnalyzer());
        Document document = Create(test, "class C { object M(IQueryable<int> items) => " + query + "; }");
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document));
        Assert.Equal("RAW451", diagnostic.Id);
        Assert.Empty(await test.ActionsAsync(document, diagnostic));
    }

    /// <summary>
    /// 通常のデリゲートに変換される IEnumerable のクエリは一律に除外しません。
    /// </summary>
    [Fact]
    public async Task RAW451_式ツリーではないクエリを修正する()
    {
        using CodeFixTest test = new(new ComparisonDirectionCodeFixProvider(), new ControlFlowStyleAnalyzer());
        const string source = "class C { object M(int[] items) => from x in items where x > 0 select x; }";
        Document document = Create(test, source);
        await test.VerifyAsync(document, Imports + "class C { object M(int[] items) => from x in items where 0 < x select x; }");
    }

    /// <summary>
    /// 一括修正で同じ文書の通常の比較だけが変わり、プロバイダーに渡る比較の形は変わりません。
    /// </summary>
    [Theory]
    [InlineData(">", "<", ExpressionType.GreaterThan)]
    [InlineData(">=", "<=", ExpressionType.GreaterThanOrEqual)]
    public async Task RAW451_一括修正でも式ツリーの左右と演算子を保つ(string op, string reversed, ExpressionType expected)
    {
        using CodeFixTest test = new(new ComparisonDirectionCodeFixProvider(), new ControlFlowStyleAnalyzer());
        string source = $$"""
            public class C
            {
                public bool Check(int n) => n {{op}} 1;
                public static IQueryable<int> Query(IQueryable<int> items) =>
                    from x in items where x {{op}} 1 select x;
            }
            """;
        Document before = Create(test, source);
        var diagnostics = await test.AnalyzeAsync(before);
        Assert.Equal(2, diagnostics.Length);
        Document after = await test.ApplyAllAsync(before, diagnostics);
        Assert.Equal(Imports + source.Replace($"n {op} 1", $"1 {reversed} n", StringComparison.Ordinal), (await after.GetTextAsync()).ToString());
        Diagnostic remaining = Assert.Single(await test.AnalyzeAsync(after));
        Assert.Empty(await test.ActionsAsync(after, remaining));

        foreach (Document document in new[] { before, after })
        {
            Compilation? compilation = await document.Project.GetCompilationAsync();
            using MemoryStream stream = new();
            Assert.True(compilation!.Emit(stream).Success);
            var method = System.Reflection.Assembly.Load(stream.ToArray()).GetType("C")!.GetMethod("Query")!;
            var query = method.CreateDelegate<Func<IQueryable<int>, IQueryable<int>>>()(Array.Empty<int>().AsQueryable());
            var call = Assert.IsAssignableFrom<MethodCallExpression>(query.Expression);
            var quote = Assert.IsAssignableFrom<UnaryExpression>(call.Arguments[1]);
            var predicate = Assert.IsAssignableFrom<LambdaExpression>(quote.Operand);
            var comparison = Assert.IsAssignableFrom<BinaryExpression>(predicate.Body);
            Assert.Equal(expected, comparison.NodeType);
            Assert.Same(predicate.Parameters[0], comparison.Left);
            Assert.Equal(1, Assert.IsAssignableFrom<ConstantExpression>(comparison.Right).Value);
        }
    }

    private const string Imports = "using System.Linq;\n";

    /// <summary>
    /// クエリの変換先を解決できるよう、実際の LINQ と式ツリーを参照します。
    /// </summary>
    private static Document Create(CodeFixTest test, string source)
    {
        Document document = test.Create(Imports + source);
        var assemblies = new[]
        {
            typeof(Queryable).Assembly,
            typeof(Enumerable).Assembly,
            typeof(Expression).Assembly,
            System.Reflection.Assembly.Load("System.Runtime"),
        };
        return document.Project.AddMetadataReferences(assemblies.Select(static a => MetadataReference.CreateFromFile(a.Location)))
            .GetDocument(document.Id)!;
    }
}
