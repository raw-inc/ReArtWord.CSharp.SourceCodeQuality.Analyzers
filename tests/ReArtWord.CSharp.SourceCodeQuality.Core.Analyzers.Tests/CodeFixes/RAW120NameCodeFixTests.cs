using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 名前の契約と参照を保てる場合だけ、宣言と参照をまとめて変更することを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW120NameCodeFixTests
{
    /// <summary>
    /// 宣言ファイルの設定だけに従い、別の partial 宣言内の参照も変更します。
    /// </summary>
    [Theory]
    [InlineData("RAW120A", "_count", "count")]
    [InlineData("RAW120B", "count", "_count")]
    public async Task RAW120_別のファイルの参照も変更する(string rule, string before, string after)
    {
        PrivateNameCodeFixProvider provider = new();
        Assert.Null(provider.GetFixAllProvider());
        using CodeFixTest test = new(provider, new PrivateFieldNamingAnalyzer(), new NamingConventionAnalyzer());
        Document source = test.Create($"partial class C {{ private int {before}; }}", config: Config(rule));
        string reference = $"partial class C {{ int M() => this.{before} + {before}; }}";
        Document other = source.Project.AddDocument("Other.cs", reference, filePath: Path.Combine(Path.GetDirectoryName(source.FilePath)!, "Other.cs"));
        Document document = other.Project.GetDocument(source.Id)!;
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document));
        Assert.Equal(rule, diagnostic.Id);
        var action = Assert.Single(await test.ActionsAsync(document, diagnostic));
        Assert.Contains("「" + before + "」", action.Title, StringComparison.Ordinal);
        Assert.Contains("「" + after + "」", action.Title, StringComparison.Ordinal);
        Document changed = await CodeFixTest.ApplyAsync(document, action);
        Assert.Equal($"partial class C {{ private int {after}; }}", (await changed.GetTextAsync()).ToString());
        Document second = changed.Project.GetDocument(other.Id)!;
        Assert.Equal($"partial class C {{ int M() => this.{after} + {after}; }}", (await second.GetTextAsync()).ToString());
        Assert.Empty(await test.AnalyzeAsync(changed));
        Assert.Empty(await test.AnalyzeAsync(second));
    }

    /// <summary>
    /// 通常のローカル変数は宣言と参照だけを変更し、同じ綴りのコメントは残します。
    /// </summary>
    [Fact]
    public async Task RAW612_通常のローカル変数を変更する()
    {
        using CodeFixTest test = new(new PrivateNameCodeFixProvider(), new NamingConventionAnalyzer());
        Document source = test.Create("class C { int M() { int item_count = 1; /* item_count */ return item_count + item_count; } }");
        const string expected = "class C { int M() { int itemCount = 1; /* item_count */ return itemCount + itemCount; } }";
        await test.VerifyAsync(source, expected, fixAll: false);
    }

    /// <summary>
    /// 既存名との衝突や、名前の変更が値や公開されるメンバーに影響する場合を除外します。
    /// </summary>
    [Theory]
    [InlineData("int itemCount = 1; int item_count = 2;")]
    [InlineData("int item_count = 1; string name = nameof(item_count);")]
    [InlineData("int item_count = 1; var dto = new { item_count };")]
    [InlineData("int item_count = 1; var tuple = (item_count, 2);")]
    [InlineData("int item__count = 1;")]
    [InlineData("foreach (int item_count in new int[1]) { }")]
    public async Task RAW612_値や束縛を保てない場合は変更しない(string body)
    {
        using CodeFixTest test = new(new PrivateNameCodeFixProvider(), new NamingConventionAnalyzer());
        Document document = test.Create("class C { void M() { " + body + " } }");
        Assert.Empty(await test.ActionsAsync(document, Assert.Single(await test.AnalyzeAsync(document))));
    }

    /// <summary>
    /// 保存対象、生成対象、同名メンバー、ローカル変数による隠蔽と名前による参照を除外します。
    /// </summary>
    [Theory]
    [InlineData("[System.Serializable] class C { int count; }")]
    [InlineData("class C { [System.NonSerialized] int count; }")]
    [InlineData("namespace UnityEngine { class MonoBehaviour { } } class C : UnityEngine.MonoBehaviour { int count; }")]
    [InlineData("class SerializeField : System.Attribute { } class C { [SerializeField] int count; }")]
    [InlineData("class ObservablePropertyAttribute : System.Attribute { } class C { [ObservableProperty] int count; }")]
    [InlineData("class C { int count; string Name => nameof(count); }")]
    [InlineData("class C { int count; string Name => \"count\"; }")]
    [InlineData("class C { int count; int _count => 0; }")]
    [InlineData("class C { int count; void M() { int _count = count; } }")]
    public async Task RAW120B_名前の契約や衝突がある場合は除外する(string source)
    {
        using CodeFixTest test = new(new PrivateNameCodeFixProvider(), new PrivateFieldNamingAnalyzer());
        Document document = test.Create(source, config: Config("RAW120B"));
        Assert.Empty(await test.ActionsAsync(document, Assert.Single(await test.AnalyzeAsync(document))));
    }

    /// <summary>
    /// 生成ファイルにまたがる参照は変更しません。
    /// </summary>
    [Fact]
    public async Task RAW120B_生成ファイル内の参照は変更しない()
    {
        using CodeFixTest test = new(new PrivateNameCodeFixProvider(), new PrivateFieldNamingAnalyzer());
        Document source = test.Create("partial class C { int count; }", config: Config("RAW120B"));
        Document other = source.Project.AddDocument("C.g.cs", "partial class C { int M() => count; }", filePath: "C.g.cs");
        Document document = other.Project.GetDocument(source.Id)!;
        Assert.Empty(await test.ActionsAsync(document, Assert.Single(await test.AnalyzeAsync(document))));
    }

    /// <summary>
    /// 競合時は RAW120C だけを報告し、命名規則を選ぶ操作を提供しません。
    /// </summary>
    [Fact]
    public async Task RAW120C_競合時に改名しない()
    {
        PrivateNameCodeFixProvider provider = new();
        using CodeFixTest test = new(provider, new PrivateFieldNamingAnalyzer(), new NamingConventionAnalyzer());
        Document document = test.Create("class C { int count; int _other; }",
            config: Config("RAW120A") + "\ndotnet_diagnostic.RAW120B.severity = error");
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document));
        Assert.Equal("RAW120C", diagnostic.Id);
        Assert.DoesNotContain(diagnostic.Id, provider.FixableDiagnosticIds);
    }

    /// <summary>
    /// RAW612 は private フィールドに修正を提示しません。
    /// </summary>
    [Fact]
    public async Task RAW612_フィールドは改名しない()
    {
        using CodeFixTest test = new(new PrivateNameCodeFixProvider(), new NamingConventionAnalyzer());
        Document document = test.Create("class C { int item_count; }");
        Assert.Empty(await test.ActionsAsync(document, Assert.Single(await test.AnalyzeAsync(document))));
    }

    /// <summary>
    /// 宣言ファイルにだけ規則を適用します。
    /// </summary>
    private static string Config(string rule) => $"[Target.cs]\ndotnet_diagnostic.{rule}.severity = error";

    /// <summary>
    /// 引数の式を呼び出し先へ渡す場合は識別子を変更しません。
    /// </summary>
    [Fact]
    public async Task RAW612_呼び出し元の式を表す文字列を変えない()
    {
        using CodeFixTest test = new(new PrivateNameCodeFixProvider(), new NamingConventionAnalyzer());
        Document document = test.Create("""
            using System.Runtime.CompilerServices;
            class C
            {
                string Show(int n, [CallerArgumentExpression("n")] string expr = "") => expr;
                string M() { int item_count = 1; return Show(item_count); }
            }
            """);
        Assert.Empty(await test.ActionsAsync(document, Assert.Single(await test.AnalyzeAsync(document))));
    }
}
