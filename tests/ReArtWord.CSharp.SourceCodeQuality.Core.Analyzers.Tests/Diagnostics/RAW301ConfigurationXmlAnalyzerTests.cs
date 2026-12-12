using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// NoWarnと許可IDの読み取りや診断位置を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持し、xUnit1030違反を避けるためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付与しません。")]
public sealed class RAW301ConfigurationXmlAnalyzerTests
{
    /// <summary>
    /// コメント内の許可IDを除外し、有効な設定と既定の許可IDを使います。
    /// </summary>
    /// <param name="extension">設定ファイルの拡張子です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData(".props")]
    [InlineData(".csproj")]
    public async Task RAW301_コメント内の許可IDは追加しない(string extension)
    {
        IReadOnlyDictionary<string, string> additionalFiles = new Dictionary<string, string>
        {
            ["/repo/Settings" + extension] = """
                <Project>
                  <PropertyGroup>
                    <!-- <RAW301AllowedNoWarnIds>CA2007</RAW301AllowedNoWarnIds> -->
                    <RAW301AllowedNoWarnIds>CA1305</RAW301AllowedNoWarnIds>
                    <!--
                    <RAW301AllowedNoWarnIds>CA2007</RAW301AllowedNoWarnIds>
                    -->
                    <NoWarn>$(NoWarn);CS1591;CA1707;CA1305;CA2007</NoWarn>
                  </PropertyGroup>
                </Project>
                """,
        };

        IReadOnlyCollection<Diagnostic> diagnostics = await AnalyzerTestHelper.AnalyzeAsync(
            "public sealed class Target { }",
            new SuppressionGovernanceAnalyzer(),
            "/repo/src/Target.cs",
            "ReArtWord.SourceCodeQuality.Domain",
            additionalFiles);

        Diagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal("RAW301", diagnostic.Id);
        Assert.Contains("CA2007", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Equal("/repo/Settings" + extension, diagnostic.Location.GetLineSpan().Path);
    }

    /// <summary>
    /// 要素全体をコメントアウトした場合も、値の一部をコメントアウトした場合も検査しません。
    /// </summary>
    /// <param name="extension">設定ファイルの拡張子です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData(".csproj")]
    [InlineData(".props")]
    [InlineData(".targets")]
    public async Task RAW301_XMLコメント内のNoWarnと診断IDを無視する(string extension)
    {
        const string xml = """
            <Project>
              <PropertyGroup>
                <!-- <NoWarn>$(NoWarn);CA2007</NoWarn> -->
                <!--
                <NoWarn>RAW120A</NoWarn>
                -->
                <NoWarn>$(NoWarn);CS1591<!-- ;CA1305 --></NoWarn>
              </PropertyGroup>
            </Project>
            """;

        Assert.Empty(await AnalyzeAsync("/repo/Settings" + extension, xml));
    }

    /// <summary>
    /// コメントや文字参照、改行の後でも、有効なIDの範囲だけを報告します。
    /// </summary>
    /// <param name="extension">設定ファイルの拡張子です。</param>
    /// <param name="propertyXml">診断位置のマーカーを付けた設定です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData(".csproj", "<!-- <NoWarn>CA2007</NoWarn> --><NoWarn>$(NoWarn);/*診断位置*/CA2007</NoWarn>")]
    [InlineData(".props", "<NoWarn>$(NoWarn);<!-- CA2007; -->/*診断位置*/CA2007<!-- ;CA1305 --></NoWarn>")]
    [InlineData(".targets", "<NoWarn>CS1591;\r\n<!-- CA2007;\r\nCA1305; -->\r\n  /*診断位置*/CA2007</NoWarn>")]
    [InlineData(".csproj", "<nowarn Condition=\"'$(Mode)' == 'CA1305'\">$(CA1305);\r\nCS1591&#59;/*診断位置*/CA2007</nowarn>")]
    [InlineData(".props", "<![CDATA[<NoWarn>CA1305</NoWarn>]]><NoWarn><![CDATA[/*診断位置*/CA2007]]></NoWarn>")]
    public async Task RAW301_有効なNoWarnの診断IDを元の位置に報告する(string extension, string propertyXml)
    {
        string path = "/repo/Settings" + extension;
        string xml = DiagnosticLocationAssert.RemoveMarker(
            $"""
            <Project xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
              <PropertyGroup>
                {propertyXml}
              </PropertyGroup>
            </Project>
            """,
            out int start);

        Diagnostic diagnostic = Assert.Single(await AnalyzeAsync(path, xml));

        Assert.Equal("RAW301", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains("CA2007", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        TextSpan span = new(start, "CA2007".Length);
        Assert.Equal(span, diagnostic.Location.SourceSpan);
        Assert.Equal(path, diagnostic.Location.GetLineSpan().Path);
        Assert.Equal(SourceText.From(xml).Lines.GetLinePositionSpan(span), diagnostic.Location.GetLineSpan().Span);
    }

    /// <summary>
    /// 設定として読み込めないXMLはNoWarnの検査にも使いません。
    /// </summary>
    /// <param name="xml">不正なXMLまたはDTDを含む設定です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("<Project><NoWarn>CA2007</NoWarn>")]
    [InlineData("<!DOCTYPE Project><Project><NoWarn>CA2007</NoWarn></Project>")]
    public async Task RAW301_読み込めないXMLのNoWarnを無視する(string xml)
    {
        Assert.Empty(await AnalyzeAsync("/repo/Settings.props", xml));
    }

    /// <summary>
    /// 指定した設定ファイルを追加して抑制規則を検証します。
    /// </summary>
    /// <param name="path">設定ファイルのパスです。</param>
    /// <param name="xml">設定ファイルの内容です。</param>
    /// <returns>報告された診断です。</returns>
    private static Task<IReadOnlyCollection<Diagnostic>> AnalyzeAsync(string path, string xml)
    {
        return AnalyzerTestHelper.AnalyzeAsync(
            "public sealed class Target { }",
            new SuppressionGovernanceAnalyzer(),
            "/repo/src/Target.cs",
            "ReArtWord.SourceCodeQuality.Domain",
            new Dictionary<string, string> { [path] = xml });
    }
}
