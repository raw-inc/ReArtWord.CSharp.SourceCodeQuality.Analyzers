using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// RAW450・RAW465・RAW466を併用したときの診断範囲と個別設定を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW466IfSequenceInteractionTests
{
    private const string Two = "if (a) { Run(); } if (b) { Run(); }";
    private const string Three = Two + " if (c) { Run(); }";
    private const string Exclusive = "if (n == 1) { Run(); } if (2 == n) { Run(); } if (n is 3) { Run(); }";
    private const string Chain = """
        if (n == 4) { Run(); }
        else if (n == 5) { Run(); }
        else if (n == 6) { Run(); }
        else if (n == 7) { Run(); }
        """;

    /// <summary>
    /// RAW465の対象区間を除き、その前後は別々に数えます。
    /// </summary>
    [Theory]
    [InlineData("", "")]
    [InlineData(Two, Two)]
    [InlineData(Three, "")]
    [InlineData("", Three)]
    [InlineData(Three, Three)]
    public async Task RAW466_排他的な区間とその前後を分けて報告する(string before, string after)
    {
        string source = Wrap(before + Exclusive + after);
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);

        int expected = 1;
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW465", source, source.IndexOf(Exclusive, StringComparison.Ordinal), "if");
        if (before == Three)
        {
            expected++;
            DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW466", source, source.IndexOf(Three, StringComparison.Ordinal), "if");
        }

        if (after == Three)
        {
            expected++;
            DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW466", source, source.LastIndexOf(Three, StringComparison.Ordinal), "if");
        }

        Assert.Equal(expected, diagnostics.Length);
        Assert.All(diagnostics, static diagnostic =>
            Assert.Contains("3個", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal));
    }

    /// <summary>
    /// 定数の重複や比較対象の変更などにより排他的と判断できない並びは、RAW466で検査します。
    /// </summary>
    [Theory]
    [InlineData("if (n == 1) Run(); if (n == 2) Run(); if (n == 1L) Run();")]
    [InlineData("if (n == 1) Run(); if (n == 2) n++; if (n == 3) Run();")]
    [InlineData("if (Value == 1) Run(); if (Value == 2) Run(); if (Value == 3) Run();")]
    [InlineData("if (n == 1) Run(); if (n == 2) Run(); if (c) Run();")]
    [InlineData("while (a) { if (n == 1) Run(); if (n == 2) { if (b) break; } if (n == 3) Run(); }")]
    public async Task RAW466_排他的と判断できない三連続では条件の整理を提案する(string body)
    {
        string source = Wrap(body);
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);
        Diagnostic diagnostic = Assert.Single(diagnostics);

        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW466", source, source.IndexOf("if (", StringComparison.Ordinal), "if");
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains("3個", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    /// <summary>
    /// 各規則を個別に無効にしても、ほかの規則で同じ区間を報告しません。
    /// </summary>
    [Theory]
    [InlineData(null, "RAW450,RAW465,RAW466")]
    [InlineData("RAW450", "RAW465,RAW466")]
    [InlineData("RAW465", "RAW450,RAW466")]
    [InlineData("RAW466", "RAW450,RAW465")]
    public async Task RAW466_各規則の有効無効でほかの診断範囲は変わらない(string? disabled, string expected)
    {
        string source = Wrap(Chain + Three + Exclusive);
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source, disabled, includeChain: true);

        Assert.Equal(expected, string.Join(",", diagnostics.Select(static diagnostic => diagnostic.Id).Order()));
        foreach (Diagnostic diagnostic in diagnostics)
        {
            string first = diagnostic.Id switch
            {
                "RAW450" => Chain,
                "RAW465" => Exclusive,
                _ => Three,
            };
            DiagnosticLocationAssert.ContainsAt(diagnostics, diagnostic.Id, source, source.IndexOf(first, StringComparison.Ordinal), "if");
            if (diagnostic.Id == "RAW466")
            {
                Assert.Contains("3個", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
            }
        }
    }

    /// <summary>
    /// 複数の規則を同じコンパイルに適用し、すべての診断を取得します。
    /// </summary>
    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source, string? disabled = null, bool includeChain = false)
    {
        CSharpCompilationOptions options = new(OutputKind.DynamicallyLinkedLibrary);
        if (disabled is not null)
        {
            options = options.WithSpecificDiagnosticOptions(
                ImmutableDictionary<string, ReportDiagnostic>.Empty.Add(disabled, ReportDiagnostic.Suppress));
        }

        CSharpCompilation compilation = CSharpCompilation.Create(
            "App", [CSharpSyntaxTree.ParseText(source)], [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)], options);
        Assert.Empty(compilation.GetDiagnostics().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        ImmutableArray<DiagnosticAnalyzer> analyzers = [new ExclusiveIfSequenceAnalyzer(), new IndependentIfSequenceAnalyzer()];
        if (includeChain)
        {
            analyzers = analyzers.Add(new ControlFlowStyleAnalyzer());
        }

        return compilation.WithAnalyzers(analyzers).GetAnalyzerDiagnosticsAsync();
    }

    /// <summary>
    /// 比較対象の変数とプロパティ、独立した条件を用意します。
    /// </summary>
    private static string Wrap(string body) => $$"""
        class Target
        {
            int Value => 1;
            void Run() { }
            void Test(bool a, bool b, bool c, int n) { {{body}} }
        }
        """;
}
