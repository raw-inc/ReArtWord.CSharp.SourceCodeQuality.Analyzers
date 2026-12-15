using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 波括弧のない本体が複数行に及ぶとき、入れ子の処理や引数に診断が広がらないことを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW441MultilineBodyLocationTests
{
    /// <summary>
    /// 波括弧で囲む文の先頭だけを示し、コメントは含めません。
    /// </summary>
    [Theory]
    [InlineData("while (b)\n    /*診断位置*/if (b)\n    {\n        break;\n    }", "RAW441", "if")]
    [InlineData("for (int i = 0; i < 2; i++)\n    /*診断位置*/System.Math.Abs(\n        i);", "RAW441", "System")]
    [InlineData("foreach (int x in items)\n    // 説明\n    /*診断位置*/Print(\n        x);", "RAW441", "Print")]
    [InlineData("if (b)\n    /*診断位置*/System.Math.Abs(\n        1);", "RAW442", "System")]
    [InlineData("if (b) { } else /* 説明 */ /*診断位置*/Print(\r\n    1);", "RAW442", "Print")]
    [InlineData("if (b) { } else if (!b)\n    /*診断位置*/Print(\n        2);", "RAW442", "Print")]
    [InlineData("if (b)\n    /*診断位置*/if (!b)\n    {\n        Print(1);\n    }", "RAW442", "if")]
    [InlineData("if (b)\n    // 前置コメント\n    /*診断位置*/Print(1); // 後置コメント", "RAW442", "Print(1);")]
    public async Task RAW441_RAW442_本体の行数に合わせて報告する(string body, string id, string expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        string source = DiagnosticLocationAssert.RemoveMarker(Wrap(body), out int start);
        var diagnostics = await AnalyzeAsync(source);
        Diagnostic diagnostic = Assert.Single(diagnostics);

        DiagnosticLocationAssert.ContainsAt(diagnostics, id, source, start, expected);
        TextSpan span = new(start, expected.Length);
        Assert.Equal(SourceText.From(source).Lines.GetLinePositionSpan(span), diagnostic.Location.GetLineSpan().Span);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
    }

    /// <summary>
    /// 入れ子のループと分岐が両方とも違反している場合は、対象文の開始位置を別々に報告します。
    /// </summary>
    [Fact]
    public async Task RAW441_RAW442_入れ子の違反を区別する()
    {
        string source = Wrap("while (b)\n    if (b)\n        Print(\n            1);");
        var diagnostics = await AnalyzeAsync(source);

        Assert.Equal(2, diagnostics.Length);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW441", source, source.IndexOf("if (b)", StringComparison.Ordinal), "if");
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW442", source, source.LastIndexOf("Print(", StringComparison.Ordinal), "Print");
    }

    /// <summary>
    /// 波括弧のある else if は、改行されていても違反ではありません。
    /// </summary>
    [Fact]
    public async Task RAW442_波括弧のある分岐は報告しない()
    {
        Assert.Empty(await AnalyzeAsync(Wrap("if (b) { Print(1); }\nelse if (!b)\n{\n    Print(2);\n}")));
    }

    /// <summary>
    /// 制御構造をメソッド内に配置します。
    /// </summary>
    private static string Wrap(string body) => "class C { void Print(int x) { } void M(bool b, int[] items)\n{\n" + body + "\n}\n}";

    /// <summary>
    /// コンパイルできるソースに制御構造の規則を適用します。
    /// </summary>
    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source) =>
        LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new ControlFlowStyleAnalyzer());
}
