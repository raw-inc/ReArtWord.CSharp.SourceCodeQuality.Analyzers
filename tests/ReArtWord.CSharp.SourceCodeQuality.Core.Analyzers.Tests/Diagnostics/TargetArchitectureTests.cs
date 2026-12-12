using Microsoft.CodeAnalysis.Diagnostics;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Configuration;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Configuration;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// コンパイルごとのTargetArchitectureの選択を検証します。
/// </summary>
public sealed class TargetArchitectureTests
{
    /// <summary>
    /// 有効な設定をプロジェクト、共通設定、既定値の順に選びます。
    /// </summary>
    /// <param name="project">プロジェクトでの指定です。</param>
    /// <param name="props">共通設定での指定です。</param>
    /// <param name="expected">期待する解析対象です。</param>
    [Theory]
    [InlineData(null, null, "Default")]
    [InlineData("Default", null, "Default")]
    [InlineData(null, "Unity", "Unity")]
    [InlineData("Unity", "Default", "Unity")]
    [InlineData("Default", "Unity", "Default")]
    [InlineData("  dEfAuLt ", "Unity", "Default")]
    [InlineData(" uNiTy ", null, "Unity")]
    [InlineData("", "Unity", "Unity")]
    [InlineData("  ", "Unity", "Unity")]
    [InlineData("Unknown", "Unity", "Unity")]
    [InlineData("$(Target)", "Unity", "Unity")]
    [InlineData("0", "Unity", "Unity")]
    [InlineData("1", "Default", "Default")]
    [InlineData("Default,Unity", null, "Default")]
    [InlineData(null, "Unknown", "Default")]
    [InlineData("Unknown", "  ", "Default")]
    public void TargetArchitecture_有効な設定を優先順に選ぶ(string? project, string? props, string expected)
    {
        Dictionary<string, string> files = new();
        if (project is not null)
        {
            files["/repo/App.csproj"] = CreateProject(project);
        }

        if (props is not null)
        {
            files["/repo/Directory.Build.props"] = CreateProject(props);
        }

        AnalyzerOptions options = AnalyzerTestHelper.CreateAnalyzerOptions(files);
        TargetArchitecture actual = AnalyzerConfigurationReader.GetTargetArchitecture(options, CancellationToken.None);

        Assert.Equal(expected, actual.ToString());
    }

    /// <summary>
    /// 対象ファイルでは、XMLコメントを除いた最後の空でない設定値を使います。
    /// </summary>
    /// <param name="path">設定ファイルのパスです。</param>
    /// <param name="xml">設定ファイルの内容です。</param>
    /// <param name="expected">期待する解析対象です。</param>
    [Theory]
    [InlineData("Game.targets", "<Project><TargetArchitecture>Unity</TargetArchitecture></Project>", "Default")]
    [InlineData("Game.csproj", "<Project><!-- <TargetArchitecture>Unity</TargetArchitecture> --></Project>", "Default")]
    [InlineData("Game.csproj", "<Project><TargetArchitecture>Unity</TargetArchitecture>", "Default")]
    [InlineData("Game.props", "<!DOCTYPE Project><Project><TargetArchitecture>Unity</TargetArchitecture></Project>", "Default")]
    [InlineData("Game.PROPS", "<Project><targetarchitecture>Unity</targetarchitecture></Project>", "Unity")]
    [InlineData("Game.csproj", "<Project><TargetArchitecture>Default</TargetArchitecture><TargetArchitecture>Unity</TargetArchitecture><TargetArchitecture /></Project>", "Unity")]
    public void TargetArchitecture_対象ファイルの有効な要素を読み取る(string path, string xml, string expected)
    {
        Dictionary<string, string> files = new() { [path] = xml };
        AnalyzerOptions options = AnalyzerTestHelper.CreateAnalyzerOptions(files);
        TargetArchitecture actual = AnalyzerConfigurationReader.GetTargetArchitecture(options, CancellationToken.None);

        Assert.Equal(expected, actual.ToString());
    }

    /// <summary>
    /// 共通設定を使うプロジェクトと、個別に上書きするプロジェクトで設定が混ざらないことを確認します。
    /// </summary>
    [Fact]
    public void TargetArchitecture_別のコンパイルに設定を持ち越さない()
    {
        const string props = "/repo/Directory.Build.props";
        AnalyzerOptions game = AnalyzerTestHelper.CreateAnalyzerOptions(new Dictionary<string, string>
        {
            [props] = CreateProject("Unity"),
            ["/repo/Game.csproj"] = "<Project />",
        });
        AnalyzerOptions library = AnalyzerTestHelper.CreateAnalyzerOptions(new Dictionary<string, string>
        {
            [props] = CreateProject("Unity"),
            ["/repo/Library.csproj"] = CreateProject("Default"),
        });

        Assert.Equal(TargetArchitecture.Unity, AnalyzerConfigurationReader.GetTargetArchitecture(game, CancellationToken.None));
        Assert.Equal(TargetArchitecture.Default, AnalyzerConfigurationReader.GetTargetArchitecture(library, CancellationToken.None));
        Assert.Equal(TargetArchitecture.Unity, AnalyzerConfigurationReader.GetTargetArchitecture(game, CancellationToken.None));
    }

    /// <summary>
    /// 解析対象を指定したプロジェクトのXMLを作成します。
    /// </summary>
    /// <param name="value">解析対象の設定値です。</param>
    /// <returns>設定ファイルの内容です。</returns>
    private static string CreateProject(string value)
    {
        return $"<Project><PropertyGroup><TargetArchitecture>{value}</TargetArchitecture></PropertyGroup></Project>";
    }
}
