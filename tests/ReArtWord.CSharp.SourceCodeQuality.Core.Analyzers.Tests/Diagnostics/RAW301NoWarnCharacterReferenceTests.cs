using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// NoWarn の文字参照を展開して判定し、元の XML 上の位置に診断することを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW301NoWarnCharacterReferenceTests
{
    /// <summary>
    /// 文字参照が ID の一部でも、診断文には実際の ID、範囲には元の表記を使います。
    /// </summary>
    [Theory]
    [InlineData(".props", "\n")]
    [InlineData(".targets", "\r\n")]
    [InlineData(".csproj", "\n")]
    public async Task RAW301_文字参照を含むIDの範囲を元の表記で報告する(string extension, string newline)
    {
        string path = "/repo/Settings" + extension;
        string xml = string.Join(newline,
            "<Project>",
            "  <PropertyGroup>",
            "    <NoWarn>CS159&#49;;RAW45&#49;;RAW120&#65;;RAW456</NoWarn>",
            "  </PropertyGroup>",
            "</Project>");

        var diagnostics = await AnalyzeAsync(path, xml);
        Assert.Equal(3, diagnostics.Count);
        AssertId(diagnostics, path, xml, "RAW45&#49;", "RAW451");
        AssertId(diagnostics, path, xml, "RAW120&#65;", "RAW120A");
        AssertId(diagnostics, path, xml, "RAW456", "RAW456");
    }

    /// <summary>
    /// 文字参照で始まる ID、連続する参照、改行、補助文字の後でも位置をずらしません。
    /// </summary>
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task RAW301_複数の変換をまたいでも後続の位置を保つ(string newline)
    {
        const string path = "/repo/Directory.Build.props";
        string xml = "<Project><NoWarn>$(NoWarn);&#x1F600;&amp;" + newline
            + "  &#82;AW&#x34;&#53;1&#59;CS159&#x31;;" + newline
            + "  RAW4&#x35;&#x36;;<!-- CA1305; --><![CDATA[CA2007]]></NoWarn></Project>";

        var diagnostics = await AnalyzeAsync(path, xml);
        Assert.Equal(3, diagnostics.Count);
        AssertId(diagnostics, path, xml, "&#82;AW&#x34;&#53;1", "RAW451");
        AssertId(diagnostics, path, xml, "RAW4&#x35;&#x36;", "RAW456");
        AssertId(diagnostics, path, xml, "CA2007", "CA2007");
    }

    /// <summary>
    /// CDATA では文字参照を展開せず、設定した許可 ID と既定の許可 ID は除外します。
    /// </summary>
    [Fact]
    public async Task RAW301_CDATAの内容はそのまま扱う()
    {
        const string path = "/repo/App.csproj";
        const string xml = "<Project><RAW301AllowedNoWarnIds>RAW451</RAW301AllowedNoWarnIds>"
            + "<NoWarn>RAW45&#49;;CA170&#55;;<![CDATA[RAW45&#54;;\r\nRAW402]]></NoWarn></Project>";
        var diagnostics = await AnalyzeAsync(path, xml);
        AssertId(diagnostics, path, xml, "RAW402", "RAW402");
        Assert.Single(diagnostics);
    }

    /// <summary>
    /// ID の内容と元ファイルのパス、文字範囲、行、列を確認します。
    /// </summary>
    private static void AssertId(
        IReadOnlyCollection<Diagnostic> diagnostics, string path, string xml, string original, string id)
    {
        TextSpan span = new(xml.IndexOf(original, StringComparison.Ordinal), original.Length);
        Diagnostic diagnostic = Assert.Single(diagnostics, d => d.Location.SourceSpan == span);
        Assert.Equal("RAW301", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains($"'{id}'", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Equal(path, diagnostic.Location.GetLineSpan().Path);
        Assert.Equal(SourceText.From(xml).Lines.GetLinePositionSpan(span), diagnostic.Location.GetLineSpan().Span);
    }

    /// <summary>
    /// 指定した XML を追加ファイルとして解析します。
    /// </summary>
    private static Task<IReadOnlyCollection<Diagnostic>> AnalyzeAsync(string path, string xml) =>
        AnalyzerTestHelper.AnalyzeAsync("class C { }", new SuppressionGovernanceAnalyzer(),
            "/repo/src/C.cs", "App", new Dictionary<string, string> { [path] = xml });
}
