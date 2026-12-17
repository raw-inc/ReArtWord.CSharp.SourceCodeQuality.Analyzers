using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// RAW467と既存の書式規則が同じ空白を重複して修正しないことを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW467SpacingTests
{
    /// <summary>
    /// 同じ位置に複数の空白や空行があっても1件の診断でまとめて修正します。
    /// </summary>
    [Theory]
    [InlineData(")  {")]
    [InlineData(")\t{")]
    [InlineData(")\n\n\n        {")]
    [InlineData(") \t\r\n\t\r\n\r\n\t   {")]
    public async Task RAW467_併用時は既存の規則と重複しない(string boundary)
    {
        using CodeFixTest test = Create(new OuterInitializerCodeFixProvider());
        Document document = test.Create(Sample(boundary));
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document));
        Assert.Equal("RAW467", diagnostic.Id);
        await test.VerifyAsync(document, Sample("){"));
    }

    /// <summary>
    /// ファイル別の設定またはpragmaで無効にしたときは、既存の規則の修正結果を維持します。
    /// </summary>
    [Theory]
    [InlineData("RAW457", ")   {", ") {")]
    [InlineData("RAW454", ")\t{", ") {")]
    [InlineData("RAW431", ")\n\n\n        {", ")\n\n        {")]
    public async Task RAW467_無効な箇所では従来どおり整形する(string id, string boundary, string expected)
    {
        using CodeFixTest test = Create(id switch
        {
            "RAW457" => new TokenSpacingCodeFixProvider(),
            "RAW454" => new WhitespaceTabCodeFixProvider(),
            _ => new BlankLineCodeFixProvider(),
        });
        string source = Sample(boundary);
        const string config = "[Target.cs]\ndotnet_diagnostic.RAW467.severity = none";
        Document disabled = test.Create(source, config: config);
        Assert.Equal(id, Assert.Single(await test.AnalyzeAsync(disabled)).Id);
        await test.VerifyAsync(disabled, Sample(expected));

        const string directive = "#pragma warning disable RAW467\n";
        Document suppressed = test.Create(directive + source);
        Assert.Equal(id, Assert.Single(await test.AnalyzeAsync(suppressed)).Id);
        await test.VerifyAsync(suppressed, directive + Sample(expected));
    }

    /// <summary>
    /// 閉じ丸括弧の前と開き波括弧の後はRAW467の修正範囲に含めません。
    /// </summary>
    [Fact]
    public async Task RAW467_対象の前後にある空白は別の規則に任せる()
    {
        using CodeFixTest test = Create(new OuterInitializerCodeFixProvider());
        Document document = test.Create(Sample("  )\n        {\t"));
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.Equal(["RAW457", "RAW467", "RAW454"], diagnostics.Select(static d => d.Id));
        Document updated = await test.ApplyAllAsync(document, [diagnostics[1]]);
        Assert.Equal(Sample("  ){\t"), (await updated.GetTextAsync()).ToString());
        Assert.Equal(["RAW457", "RAW454"], (await test.AnalyzeAsync(updated)).Select(static d => d.Id));
    }

    /// <summary>
    /// 同じ生成式でも、ラムダ本体の開き波括弧はRAW452だけが扱います。
    /// </summary>
    [Fact]
    public async Task RAW467_ラムダ本体の配置は変更しない()
    {
        using CodeFixTest test = Create(new OuterInitializerCodeFixProvider());
        const string start = """
            record Stage(System.Action Run)
            {
                public int Order;
                Stage Create() => new(() => {
                    Run();
                })
            """;
        const string end = "{ Order = 2 };\n}";
        Document document = test.Create(start + " " + end);
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.Equal(["RAW452", "RAW467"], diagnostics.Select(static d => d.Id));
        Document updated = await test.ApplyAllAsync(document, [diagnostics[1]]);
        Assert.Equal(start + end, (await updated.GetTextAsync()).ToString());
        Assert.Equal("RAW452", Assert.Single(await test.AnalyzeAsync(updated)).Id);
    }

    /// <summary>
    /// 波括弧、タブ、連続スペース、空行の各規則を同時に適用します。
    /// </summary>
    private static CodeFixTest Create(CodeFixProvider provider) => new(provider,
        new OuterInitializerAnalyzer(), new BracePlacementAnalyzer(), new WhitespaceTabAnalyzer(),
        new OperatorSeparatorSpacingAnalyzer(), new ExecutableBlankLineAnalyzer());

    /// <summary>
    /// RAW431の対象となるメソッド内で、丸括弧と波括弧の前後に指定した空白を置きます。
    /// </summary>
    private static string Sample(string boundary) => $$"""
        record Panel(object Content)
        {
            public int Size;
            Panel Create()
            {
                return new(new Panel(1)
                {
                    Size = 1
                }{{boundary}}
                    Size = 2
                };
            }
        }
        """;
}
