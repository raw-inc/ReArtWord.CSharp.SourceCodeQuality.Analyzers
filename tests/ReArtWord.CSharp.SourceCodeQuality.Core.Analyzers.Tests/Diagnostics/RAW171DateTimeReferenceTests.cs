using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using System.Globalization;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// DateTime の型名と、DateTime の値を返す式の識別子を区別します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW171DateTimeReferenceTests
{
    /// <summary>
    /// 戻り値と静的アクセスの型名だけを示し、メンバー名を重ねて報告しません。
    /// </summary>
    [Fact]
    public async Task RAW171_型名とメンバー名を区別する()
    {
        const string source = "using System; class C { DateTime Clock() => DateTime.Now; }";
        var diagnostics = await AnalyzeAsync(source);
        Assert.Equal(2, diagnostics.Count);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW171", source, source.IndexOf("DateTime", StringComparison.Ordinal), "DateTime");
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW171", source, source.LastIndexOf("DateTime", StringComparison.Ordinal), "DateTime");
        Assert.All(diagnostics, static d => Assert.Contains("'DateTime'", d.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal));
    }

    /// <summary>
    /// 推論型、ローカル変数、プロパティ、引数の読み取りは型名ではありません。
    /// </summary>
    [Fact]
    public async Task RAW171_値を参照する識別子には報告しない()
    {
        const string source = """
            class C
            {
                object Day(System.DateTime input)
                {
                    var local = input.Date;
                    return local;
                }
            }
            """;
        var diagnostics = await AnalyzeAsync(source);
        Assert.Single(diagnostics);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW171", source, source.IndexOf("DateTime", StringComparison.Ordinal), "DateTime");
    }

    /// <summary>
    /// 型の別名と、完全修飾された型引数の識別子を検出します。
    /// </summary>
    [Fact]
    public async Task RAW171_別名と型引数も型の使用として扱う()
    {
        const string source = """
            using Instant = System.DateTime;
            class C
            {
                System.Collections.Generic.List<global::System.DateTime> values;
                Instant Clock() => Instant.UtcNow;
            }
            """;
        var diagnostics = await AnalyzeAsync(source);
        string[] names = ["DateTime", "DateTime", "Instant", "Instant"];
        int offset = 0;
        Assert.Equal(names.Length, diagnostics.Count);
        foreach (string name in names)
        {
            int start = source.IndexOf(name, offset, StringComparison.Ordinal);
            DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW171", source, start, name);
            Diagnostic item = Assert.Single(diagnostics, d => d.Location.SourceSpan.Start == start);
            Assert.Contains($"'{name}'", item.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
            offset = start + name.Length;
        }
    }

    /// <summary>
    /// 対象外のフレームワークや別の型は報告しません。
    /// </summary>
    [Theory]
    [InlineData("NET6_0", "System.DateTime")]
    [InlineData("NET8_0", "System.DateTimeOffset")]
    public async Task RAW171_対象外の型や環境を除外する(string framework, string type)
    {
        Assert.Empty(await AnalyzeAsync($"class C {{ {type} Clock() => {type}.Now; }}", framework));
    }

    /// <summary>
    /// 対象フレームワークを指定して解析します。
    /// </summary>
    private static Task<IReadOnlyCollection<Diagnostic>> AnalyzeAsync(string source, string framework = "NET8_0") =>
        AnalyzerTestHelper.AnalyzeAsync(source, new DateTimeUsageAnalyzer(), "/repo/src/C.cs", "App", preprocessorSymbols: [framework]);
}
