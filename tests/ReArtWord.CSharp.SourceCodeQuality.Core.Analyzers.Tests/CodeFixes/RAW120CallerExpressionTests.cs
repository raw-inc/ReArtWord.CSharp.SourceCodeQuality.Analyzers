using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 名前変更が呼び出し先へ渡す引数の文字列を変えないことを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW120CallerExpressionTests
{
    /// <summary>
    /// 別の partial 宣言の参照で式が取得されるときは、フィールドの改名全体を見送ります。
    /// </summary>
    [Theory]
    [InlineData("RAW120A", "_count", "c[c._count]")]
    [InlineData("RAW120B", "count", "c[c.count]")]
    [InlineData("RAW120A", "_count", "c.Show(c._count)")]
    [InlineData("RAW120B", "count", "c.Show(n: c.count)")]
    public async Task RAW120_別ファイルの式の参照も保護する(string id, string field, string call)
    {
        using CodeFixTest test = new(new PrivateNameCodeFixProvider(), new PrivateFieldNamingAnalyzer());
        Document first = test.Create($"public partial class C {{ private int {field} = 1; int Read() => {field}; }}",
            config: $"[Target.cs]\ndotnet_diagnostic.{id}.severity = error");
        string source = Members + "public static string Run() { C c = new C(); return " + call + "; } }";
        Document second = first.Project.AddDocument("Other.cs", source, filePath: Path.Combine(Path.GetDirectoryName(first.FilePath)!, "Other.cs"));
        Document document = second.Project.GetDocument(first.Id)!;
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document));
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal("c." + field, await RunAsync(document));
        Assert.Empty(await test.ActionsAsync(document, diagnostic));
    }

    /// <summary>
    /// 式を記録する引数に含まれるローカル変数は、名前付き引数や括弧の有無にかかわらず変更しません。
    /// </summary>
    [Theory]
    [InlineData("c[item_count]", "item_count")]
    [InlineData("c[n: item_count + 1]", "item_count + 1")]
    [InlineData("c[(item_count)]", "item_count")]
    [InlineData("c.Show(item_count)", "item_count")]
    [InlineData("c[c.Identity(item_count)]", "c.Identity(item_count)")]
    public async Task RAW612_実行時に名前が使われる場合は変更しない(string expression, string expected)
    {
        using CodeFixTest test = new(new PrivateNameCodeFixProvider(), new NamingConventionAnalyzer());
        Document document = test.Create(Members + "public static string Run() { C c = new C(); int item_count = 1; return " + expression + "; } }");
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document));
        Assert.Equal("RAW612", diagnostic.Id);
        Assert.Equal(expected, await RunAsync(document));
        Assert.Empty(await test.ActionsAsync(document, diagnostic));
    }

    /// <summary>
    /// 通常の参照や、文字列が明示された呼び出しでは、変更前後で戻り値が同じことを確認します。
    /// </summary>
    [Theory]
    [InlineData("RAW120A", "_count", "c[c._count, \"fixed\"]", "fixed")]
    [InlineData("RAW120B", "count", "c.Show(c.count, \"fixed\")", "fixed")]
    [InlineData("RAW612", "item_count", "c[item_count, \"fixed\"]", "fixed")]
    [InlineData("RAW612", "item_count", "c[item_count, 1]", "ordinary")]
    [InlineData("RAW612", "item_count", "c.Show(1, other: item_count)", "1")]
    [InlineData("RAW120A", "_count", "c[c._count, 1]", "ordinary")]
    [InlineData("RAW120B", "count", "c[c.count, 1]", "ordinary")]
    public async Task RAW120_参照の文字列が渡らない場合は変更できる(string id, string name, string expression, string expected)
    {
        using CodeFixTest test = new(new PrivateNameCodeFixProvider(), new PrivateFieldNamingAnalyzer(), new NamingConventionAnalyzer());
        bool local = id == "RAW612";
        string declaration = "int " + name + " = 1;";
        string code = Members + (local ? "" : declaration) + "public static string Run() { C c = new C(); "
            + (local ? declaration : "") + " return " + expression + "; } }";
        Document before = test.Create(code, config: $"[Target.cs]\ndotnet_diagnostic.{id}.severity = error");
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(before));
        Assert.Equal(id, diagnostic.Id);
        var action = Assert.Single(await test.ActionsAsync(before, diagnostic));
        Document after = await CodeFixTest.ApplyAsync(before, action);
        Assert.Empty(await test.AnalyzeAsync(after));
        Assert.Equal(expected, await RunAsync(before));
        Assert.Equal(expected, await RunAsync(after));
    }

    private const string Members = """
        using System.Runtime.CompilerServices;
        public partial class C
        {
            string this[int n, [CallerArgumentExpression("n")] string expr = ""] => expr;
            string this[int n, int other] => "ordinary";
            string Show(int n, [CallerArgumentExpression("n")] string expr = "", int other = 0) => expr;
            int Identity(int n) => n;
        """;

    /// <summary>
    /// 呼び出し先で実際に受け取る文字列を返します。
    /// </summary>
    private static async Task<string> RunAsync(Document document)
    {
        Compilation? compilation = await document.Project.GetCompilationAsync();
        using MemoryStream stream = new();
        Assert.True(compilation!.Emit(stream).Success);
        return System.Reflection.Assembly.Load(stream.ToArray()).GetType("C")!.GetMethod("Run")!.CreateDelegate<Func<string>>()();
    }
}
