using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 複数行の初期化子やブロック形式のラムダで終わる文と、次の文との境界を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW432StatementSpacingAnalyzerTests
{
    private const string Header = "class C { int Value; C() { } C(C other) { } "
        + "static C Make(C item) => item; static C Run(System.Action action) => new(); "
        + "static void Use(object item) { } void M() {\n";

    /// <summary>
    /// 宣言、代入、呼び出しの末尾だけを対象にし、次行の行頭または同一行の文頭を示します。
    /// </summary>
    [Theory]
    [InlineData("C item = new()\n{\n    Value = 1\n};\n/*診断位置*/    Use(item);")]
    [InlineData("C item; item = new C {\n    Value = 1 };  /*診断位置*/Use(item);")]
    [InlineData("int[] items = {\n    1, 2\n};\n/*診断位置*/Use(items);")]
    [InlineData("Use(new System.Collections.Generic.List<int> {\n    1, 2\n});\n/*診断位置*/Use(3);")]
    [InlineData("Use(new[] {\n    1, 2\n});\n/*診断位置*/Use(3);")]
    [InlineData("var item = new {\n    Value = 3\n};\n/*診断位置*/Use(item);")]
    [InlineData("C item = Make(new C {\n    Value = 3\n});\n/*診断位置*/Use(item);")]
    [InlineData("System.Action work = () =>\n{\n    Use(1);\n};\n/*診断位置*/work();")]
    [InlineData("Run(() =>\n{\n    Use(1);\n});/*診断位置*/Use(2);")]
    [InlineData("C item = Run(() =>\n{\n    Use(1);\n});\n/*診断位置*/Use(item);")]
    [InlineData("void Repeat(int n, System.Action work) { } Repeat(2, () => {\n    Use(1);\n});\n/*診断位置*/Use(3);")]
    [InlineData("C item = new C(new C {\n    Value = 1\n}){\n    Value = 2\n};\n/*診断位置*/Use(item);")]
    [InlineData("void Local() { Use(new C {\n});\n/*診断位置*/Use(2); } Local();")]
    [InlineData("Run(() => { Use(new C {\n});\n/*診断位置*/Use(2); });")]
    [InlineData("switch (Value) { case 0: Use(new C {\n});\n/*診断位置*/break; default: break; }")]
    public async Task RAW432_同じ並びの次の文を示す(string body)
    {
        foreach (string newline in new[] { "\n", "\r\n" })
        {
            string marked = (Header + body + "\n} }").Replace("\n", newline, StringComparison.Ordinal);
            string source = DiagnosticLocationAssert.RemoveMarker(marked, out int start);
            Diagnostic diagnostic = Assert.Single(await AnalyzeAsync(source));
            TextSpan expected = new(start, 0);
            Assert.Equal("RAW432", diagnostic.Id);
            Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
            Assert.Equal("可読性", diagnostic.Descriptor.Category);
            Assert.Equal(expected, diagnostic.Location.SourceSpan);
            Assert.Equal(SourceText.From(source).Lines.GetLinePositionSpan(expected), diagnostic.Location.GetLineSpan().Span);
        }
    }

    /// <summary>
    /// 文中の波括弧、単なる折り返し、別のブロックや指示行をまたぐ境界は対象外です。
    /// </summary>
    [Theory]
    [InlineData("C item = new() { Value = 1 };\nUse(item);")]
    [InlineData("Use(\n    new C { Value = 1 });\nUse(2);")]
    [InlineData("Run(() => { Use(1); });\nUse(2);")]
    [InlineData("Use(\n    1);\nUse(2);")]
    [InlineData("void Pair(System.Action work, int i) { } Pair(() => {\n    Use(1);\n}, 2);\nUse(3);")]
    [InlineData("Run(() => {\n    Use(1);\n}).ToString();\nUse(2);")]
    [InlineData("C first = new() {\n    Value = 1\n}, last = new();\nUse(first);")]
    [InlineData("int x = Value switch {\n    _ => 1\n};\nUse(x);")]
    [InlineData("switch (Value) { case 0: return; Use(new C {\n}); case 1: break; }")]
    [InlineData("Use(@\"};\n});\");\nUse(1);")]
    [InlineData("if (Value == 0) { Use(new C {\n}); }\nUse(1);")]
    [InlineData("if (Value == 0) Use(new C {\n});\nUse(1);")]
    [InlineData("Use(new C {\n});\n \t \nUse(1);")]
    [InlineData("Use(new C {\n}); // 末尾\n \t \n// 説明\nUse(1);")]
    [InlineData("Use(new C {\n});\n\n\nUse(1);")]
    [InlineData("Use(new C {\n});\n#if false\nUse(2);\n#endif\nUse(1);")]
    [InlineData("Use(new C {\n});\n#region 次\nUse(1);\n#endregion")]
    [InlineData("Use(new C {\n});\n// 終了")]
    [InlineData("Use(new C {\n});")]
    public async Task RAW432_空行を要求しない場合は報告しない(string body)
    {
        Assert.Empty(await AnalyzeAsync(Header + body + "\n} }"));
    }

    /// <summary>
    /// メンバー間は文の並びに含めません。
    /// </summary>
    [Fact]
    public async Task RAW432_フィールドとプロパティは検査しない()
    {
        const string source = "class C { C item = new() {\n};\nC Item { get; } = new() {\n};\nvoid M() { } }";
        Assert.Empty(await AnalyzeAsync(source));
    }

    /// <summary>
    /// 利用先のテストコードは対象にし、生成コードとCoreの解析テストは除外します。
    /// </summary>
    [Theory]
    [InlineData("/repo/tests/App.Tests/C.cs", "App.Tests", true)]
    [InlineData("/repo/tests/ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests/C.cs", "App.Tests", false)]
    [InlineData("/repo/tests/App.Tests/C.cs", "ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests", false)]
    [InlineData("/repo/src/C.g.cs", "App", false)]
    [InlineData("/repo/obj/C.cs", "App", false)]
    public async Task RAW432_既存の書式規則と同じ範囲を検査する(string path, string assembly, bool expected)
    {
        var diagnostics = await AnalyzerTestHelper.AnalyzeAsync(
            Header + "Use(new C {\n});\nUse(1); } }", new StatementSpacingAnalyzer(), path, assembly);
        Assert.Equal(expected ? 1 : 0, diagnostics.Count);
        Assert.All(diagnostics, static diagnostic => Assert.Equal("RAW432", diagnostic.Id));
    }

    /// <summary>
    /// コンパイルできるソースで文間の空行だけを検査します。
    /// </summary>
    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source) =>
        LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new StatementSpacingAnalyzer());
}
