using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.MVVM.Analyzers.Application;
using ReArtWord.CSharp.SourceCodeQuality.MVVM.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.MVVM.Analyzers.Tests.CodeFixes;

/// <summary>
/// 実際の Toolkit 属性を使い、文字列の値と nameof の参照先を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAWMVVM006CodeFixTests
{
    /// <summary>
    /// メソッド、基底型のプロパティ、キーワードと同じ名前を扱います。
    /// </summary>
    [Theory]
    [InlineData("bool CanSave() => true;", "CanSave", "CanSave")]
    [InlineData("bool @class => true;", "class", "@class")]
    [InlineData("", "Enabled", "Enabled")]
    public async Task RAWMVVM006_参照できるメンバーを指定する(string member, string value, string name)
    {
        using CodeFixTest test = new(new ToolkitNameofCodeFixProvider(), new MvvmToolkitUsageAnalyzer());
        string prefix = "class B { protected bool Enabled => true; } partial class C : B { " + member + " [RelayCommand(CanExecute = ";
        const string end = ")] void Save() { } }";
        Document document = Create(test, prefix + "\"" + value + "\"" + end);
        await test.VerifyAsync(document, Imports + prefix + "nameof(" + name + ")" + end);
    }

    /// <summary>
    /// 連結式、存在しない名前、オーバーロード、アクセスできない基底メンバーは変更しません。
    /// </summary>
    [Theory]
    [InlineData("bool CanSave() => true;", "\"Can\" + \"Save\"")]
    [InlineData("", "\"Missing\"")]
    [InlineData("bool CanSave() => true; bool CanSave(int n) => true;", "\"CanSave\"")]
    [InlineData("", "\"Hidden\"")]
    [InlineData("int CanSave => 1;", "\"CanSave\"")]
    public async Task RAWMVVM006_対象を特定できない引数には提案しない(string member, string argument)
    {
        using CodeFixTest test = new(new ToolkitNameofCodeFixProvider(), new MvvmToolkitUsageAnalyzer());
        Document document = Create(test, "class B { private bool Hidden => true; } partial class C : B { " + member
            + " [RelayCommand(CanExecute = " + argument + ")] void Save() { } }");
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.NotEmpty(diagnostics);
        foreach (Diagnostic diagnostic in diagnostics)
        {
            Assert.Empty(await test.ActionsAsync(document, diagnostic));
        }
    }

    /// <summary>
    /// 生成側のプロパティを参照し、属性のあるファイルだけを編集します。
    /// </summary>
    [Fact]
    public async Task RAWMVVM007_複数引数と生成プロパティを扱う()
    {
        using CodeFixTest test = new(new ToolkitNameofCodeFixProvider(), new MvvmToolkitUsageAnalyzer());
        const string first = "partial class C { public string Caption => Title; [NotifyPropertyChangedFor(";
        const string last = ")] string text; }";
        const string generated = "partial class C { public string Title => text; }";
        Document source = Create(test, first + "\"Caption\", \"Title\"" + last);
        Document second = source.Project.AddDocument("C.g.cs", generated, filePath: "C.g.cs");
        Document document = second.Project.GetDocument(source.Id)!;
        await test.VerifyAsync(document, Imports + first + "nameof(Caption), nameof(Title)" + last);
        var updated = await test.ApplyAllAsync(document, await test.AnalyzeAsync(document));
        Assert.Equal(generated, (await updated.Project.GetDocument(second.Id)!.GetTextAsync()).ToString());
    }

    /// <summary>
    /// 別の同名属性や既に nameof を使っている引数は修正しません。
    /// </summary>
    [Theory]
    [InlineData("class RelayCommandAttribute : System.Attribute { public string CanExecute { get; set; } } class C { bool Ready => true; [RelayCommand(CanExecute = \"Ready\")] void Save() { } }")]
    [InlineData("class C { bool Ready => true; [RelayCommand(CanExecute = nameof(Ready))] void Save() { } }")]
    public async Task RAWMVVM006_対象外の属性を変更しない(string source)
    {
        using CodeFixTest test = new(new ToolkitNameofCodeFixProvider(), new MvvmToolkitUsageAnalyzer());
        Document document = Create(test, source);
        foreach (Diagnostic diagnostic in await test.AnalyzeAsync(document))
        {
            Assert.Empty(await test.ActionsAsync(document, diagnostic));
        }
    }

    private const string Imports = "using CommunityToolkit.Mvvm.Input; using CommunityToolkit.Mvvm.ComponentModel; ";

    /// <summary>
    /// Toolkit の実アセンブリを参照し、属性に関する診断だけを有効にします。
    /// </summary>
    private static Document Create(CodeFixTest test, string source)
    {
        const string config = """
            [*.cs]
            dotnet_analyzer_diagnostic.severity = none
            dotnet_diagnostic.RAWMVVM006.severity = error
            dotnet_diagnostic.RAWMVVM007.severity = error
            """;
        Document document = test.Create(Imports + source, config: config);
        return document.Project
            .AddMetadataReference(MetadataReference.CreateFromFile(Path.Combine(AppContext.BaseDirectory, "Fixtures", "CommunityToolkit.Mvvm.dll")))
            .AddMetadataReference(MetadataReference.CreateFromFile(System.Reflection.Assembly.Load("System.Runtime").Location))
            .GetDocument(document.Id)!;
    }
}
