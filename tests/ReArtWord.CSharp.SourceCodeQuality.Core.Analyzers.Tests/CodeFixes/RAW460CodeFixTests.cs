using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// null 判定の演算子と使用可能なパターンを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW460CodeFixTests
{
    /// <summary>
    /// 個別に修正し、変更後の文書全体と診断を確認します。
    /// </summary>
    [Theory]
    [InlineData("class C { bool F(object x) => null == x; }", "class C { bool F(object x) => x is null; }")]
    [InlineData("class C { bool F(object x) => !(null != x) || x == null; }", "class C { bool F(object x) => !(x is not null) || x is null; }")]
    [InlineData("class C { bool F<T>(T x) where T : class => x != null; }", "class C { bool F<T>(T x) where T : class => x is not null; }")]
    [InlineData("class C { object Get() => null; bool F() => Get() == null; }", "class C { object Get() => null; bool F() => Get() is null; }")]
    [InlineData("class C { bool F(string x) => x == null; }", "class C { bool F(string x) => x is null; }")]
    public async Task RAW460_修正範囲と再解析結果を確認する(string source, string expected)
    {
        using CodeFixTest test = new(new NullPatternCodeFixProvider(), new NullAndStringComparisonAnalyzer());
        await test.VerifyAsync(test.Create(source), expected, fixAll: false);
    }

    /// <summary>
    /// 診断があっても安全に修正できない場合は候補を出しません。
    /// </summary>
    [Theory]
    [InlineData("class C { bool F(object value) { dynamic x = value; return x == null; } }")]
    [InlineData("class C { bool F(int? x) => x == null; }")]
    [InlineData("class C { bool F<T>(T x) => x == null; }")]
    [InlineData("class C { bool F(object x) => x /* keep */ != null; }")]
    [InlineData("class C { public static bool operator ==(C a, C b) => true; public static bool operator !=(C a, C b) => false; bool F(C x) => x == null; }")]
    [InlineData("class C { public static implicit operator string(C x) => \"\"; bool M(C x) => (string)x == null; }")]
    public async Task RAW460_自動修正できない場合は候補を出さない(string source)
    {
        using CodeFixTest test = new(new NullPatternCodeFixProvider(), new NullAndStringComparisonAnalyzer());
        Document document = test.Create(source);
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.NotEmpty(diagnostics);
        foreach (Diagnostic item in diagnostics)
        {
            Assert.Empty(await test.ActionsAsync(document, item));
        }
    }

    /// <summary>
    /// C# 7 より前には提案せず、否定は C# 9 から not パターンに変更します。
    /// </summary>
    [Theory]
    [InlineData(LanguageVersion.CSharp6, null)]
    [InlineData(LanguageVersion.CSharp7, "!(x is null)")]
    [InlineData(LanguageVersion.CSharp8, "!(x is null)")]
    [InlineData(LanguageVersion.CSharp9, "x is not null")]
    public async Task RAW460_言語版で否定の形を選ぶ(LanguageVersion version, string? replacement)
    {
        using CodeFixTest test = new(new NullPatternCodeFixProvider(), new NullAndStringComparisonAnalyzer());
        const string start = "class C { bool M(object x) => ";
        Document document = test.Create(start + "null != x; }", version);
        if (replacement is null)
        {
            Assert.Empty(await test.ActionsAsync(document, Assert.Single(await test.AnalyzeAsync(document))));
            return;
        }

        await test.VerifyAsync(document, start + replacement + "; }", fixAll: false);
    }

    /// <summary>
    /// Unity の設定にかかわらず独自の比較は修正せず、文字列同士の RAW461 も残します。
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RAW460_Unityの演算子と文字列比較を区別する(bool unity)
    {
        using CodeFixTest test = new(new NullPatternCodeFixProvider(), new NullAndStringComparisonAnalyzer());
        Document document = test.Create("""
            namespace UnityEngine
            {
                class Object
                {
                    public static bool operator ==(Object x, Object y) => true;
                    public static bool operator !=(Object x, Object y) => false;
                    bool M(Object x, string a, string b) => x != null && a == b;
                }
            }
            """);
        if (unity)
        {
            document = document.Project.AddAdditionalDocument("Sample.csproj",
                "<Project><TargetArchitecture>Unity</TargetArchitecture></Project>", filePath: "Sample.csproj").Project.GetDocument(document.Id)!;
        }

        var diagnostics = await test.AnalyzeAsync(document);
        Assert.Contains(diagnostics, static d => d.Id == "RAW461");
        Assert.Empty(await test.ActionsAsync(document, Assert.Single(diagnostics, static d => d.Id == "RAW460")));
    }

    /// <summary>
    /// 式ツリーに記録される比較の種類を変更しません。
    /// </summary>
    [Fact]
    public async Task RAW460_式ツリーの比較は変更しない()
    {
        using CodeFixTest test = new(new NullPatternCodeFixProvider(), new NullAndStringComparisonAnalyzer());
        Document source = test.Create("class C { System.Linq.Expressions.Expression<System.Func<object, bool>> F = x => x == null; }");
        Document document = source.Project
            .AddMetadataReference(MetadataReference.CreateFromFile(typeof(System.Linq.Expressions.Expression).Assembly.Location))
            .AddMetadataReference(MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Runtime").Location))
            .GetDocument(source.Id)!;
        Assert.Empty(await test.ActionsAsync(document, Assert.Single(await test.AnalyzeAsync(document))));
    }

    /// <summary>
    /// ポインター比較には参照型向けのパターンを提示しません。
    /// </summary>
    [Fact]
    public async Task RAW460_ポインター比較は対象外にする()
    {
        using CodeFixTest test = new(new NullPatternCodeFixProvider(), new NullAndStringComparisonAnalyzer());
        Document source = test.Create("unsafe class C { bool F(int* ptr) => ptr == null; }");
        var options = (CSharpCompilationOptions)source.Project.CompilationOptions!;
        Document document = source.Project.WithCompilationOptions(options.WithAllowUnsafe(true)).GetDocument(source.Id)!;
        Assert.Empty(await test.ActionsAsync(document, Assert.Single(await test.AnalyzeAsync(document))));
    }
}
