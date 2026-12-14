using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// private フィールドの命名規則が競合したときの報告単位と代表位置を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW120CFileConflictTests
{
    /// <summary>
    /// 定数や公開フィールドを除き、最初の対象フィールドだけで報告します。
    /// </summary>
    [Fact]
    public async Task RAW120C_同じファイルの複数の宣言を代表位置にまとめる()
    {
        string source = DiagnosticLocationAssert.RemoveMarker("""
            namespace Example;
            class First
            {
                private const int Limit = 1;
                public int Public;
                private static int /*診断位置*/_first, second;
                private readonly int third;
            }
            class Last { private int fourth; }
            """, out int start);

        for (int attempt = 0; attempt < 3; attempt++)
        {
            var diagnostics = await FieldNamingTestHelper.AnalyzeAsync(source, ConflictingSettings());
            Diagnostic diagnostic = Assert.Single(diagnostics);
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
            DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW120C", source, start, "_first");
        }
    }

    /// <summary>
    /// 同じ名前の partial 型でも、ファイル内の最初のフィールドと設定を使います。
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RAW120C_宣言順の異なるファイルと個別設定を区別する(bool reverse)
    {
        const string a = "/repo/src/A.cs";
        const string b = "/repo/src/B.cs";
        const string c = "/repo/src/C.cs";
        const string first = "partial class Box { int alpha; int beta; }";
        const string second = "partial class Box { class Nested { int first; } int last; }";
        const string third = "partial class Box { int wrong; int alsoWrong; }";
        Dictionary<string, string> sources = reverse
            ? new() { [b] = second, [a] = first, [c] = third }
            : new() { [a] = first, [b] = second, [c] = third };
        FieldNamingSyntaxTreeOptions provider = new(
            new Dictionary<string, IReadOnlyDictionary<string, ReportDiagnostic>>
            {
                [c] = new Dictionary<string, ReportDiagnostic> { ["RAW120A"] = ReportDiagnostic.Suppress },
            },
            ConflictingSettings());
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary).WithSyntaxTreeOptionsProvider(provider);
        var diagnostics = await FieldNamingTestHelper.AnalyzeAsync(sources, options);

        Assert.Equal(4, diagnostics.Length);
        VerifyConflict(diagnostics, a, first, "alpha");
        VerifyConflict(diagnostics, b, second, "first");
        Assert.Equal(2, diagnostics.Count(static d => d.Id == "RAW120B" && d.Location.SourceTree?.FilePath == c));
    }

    /// <summary>
    /// 命名規則の対象になるフィールドがなければ競合を報告しません。
    /// </summary>
    [Theory]
    [InlineData("class C { private const int N = 0; public int Value; }")]
    [InlineData("class C { int Value { get; set; } void M() { int x = 0; } }")]
    [InlineData("interface ICounter { int Count { get; } }")]
    public async Task RAW120C_対象フィールドがなければ報告しない(string source)
    {
        Assert.Empty(await FieldNamingTestHelper.AnalyzeAsync(source, ConflictingSettings()));
    }

    /// <summary>
    /// private フィールドの命名規則を両方とも有効にします。
    /// </summary>
    private static Dictionary<string, ReportDiagnostic> ConflictingSettings() => new()
    {
        ["RAW120A"] = ReportDiagnostic.Error,
        ["RAW120B"] = ReportDiagnostic.Error,
    };

    /// <summary>
    /// ファイル内の診断が1件であり、指定した識別子を示すことを確認します。
    /// </summary>
    private static void VerifyConflict(ImmutableArray<Diagnostic> diagnostics, string path, string source, string name)
    {
        Diagnostic item = Assert.Single(diagnostics, d => d.Location.SourceTree?.FilePath == path);
        DiagnosticLocationAssert.ContainsAt([item], "RAW120C", source, source.IndexOf(name, StringComparison.Ordinal), name);
    }
}
