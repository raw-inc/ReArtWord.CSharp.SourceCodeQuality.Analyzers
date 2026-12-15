using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// コメントの内容やインデントではなく、空行の過不足がある位置を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW401CommentSpacingLocationTests
{
    /// <summary>
    /// コメント群の前に空行を挿入する位置と、削除できる余分な空行の範囲を区別します。
    /// </summary>
    [Theory]
    [InlineData("// 説明")]
    [InlineData("// 説明\n    // 続き")]
    [InlineData("/* 説明\n       続き */")]
    [InlineData("/// <summary>説明です。</summary>")]
    [InlineData("/// <summary>\n    /// 説明です。\n    /// </summary>")]
    public async Task RAW401_RAW402_コメント群の先頭だけで判定する(string comment)
    {
        ArgumentNullException.ThrowIfNull(comment);
        foreach (string newline in new[] { "\n", "\r\n" })
        {
            string start = "class C" + newline + "{" + newline;
            string after = "    " + comment.Replace("\n", newline, StringComparison.Ordinal)
                + newline + "    void M() { }" + newline + "}";
            string previous = start + "    int value;" + newline;
            string extra = "  " + newline + newline;
            await VerifyAsync("RAW401", previous, "", after);
            await VerifyAsync("RAW401", previous + newline, extra, after);
            await VerifyAsync("RAW402", start, extra, after);
            Assert.Empty(await AnalyzeAsync(previous + newline + after));
            Assert.Empty(await AnalyzeAsync(start + after));
        }
    }

    /// <summary>
    /// メンバー間と実行ブロック内で同じ空行を指す規則と、余分な行の開始位置を揃えます。
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RAW401_同じ空行の境界を他規則と共有する(bool member)
    {
        string before = member ? "class C\n{\n    void A() { }\n\n" : "class C\n{\n    void A()\n    {\n        _ = 1;\n\n";
        string after = member ? "    // 説明\n    void B() { }\n}" : "        // 説明\n        _ = 2;\n    }\n}";
        string source = before + "\n" + after;
        var compilation = CSharpCompilation.Create(
            "App", [CSharpSyntaxTree.ParseText(source)], [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var diagnostics = await compilation.WithAnalyzers(
            [new CommentSpacingAnalyzer(), new MemberSpacingAnalyzer(), new ExecutableBlankLineAnalyzer()]).GetAnalyzerDiagnosticsAsync();

        Assert.Equal(2, diagnostics.Length);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW401", source, before.Length, "\n");
        DiagnosticLocationAssert.ContainsAt(diagnostics, member ? "RAW430" : "RAW431", source, before.Length, "");
    }

    /// <summary>
    /// 過剰な場合は範囲を取り除いてもコメントが変わらず、再解析で診断が消えることを確認します。
    /// </summary>
    private static async Task VerifyAsync(string id, string before, string extra, string after)
    {
        string source = before + extra + after;
        Diagnostic d = Assert.Single(await AnalyzeAsync(source));
        TextSpan expected = new(before.Length, extra.Length);
        Assert.Equal(id, d.Id);
        Assert.Equal(expected, d.Location.SourceSpan);
        Assert.Equal(SourceText.From(source).Lines.GetLinePositionSpan(expected), d.Location.GetLineSpan().Span);
        string replacement = extra.Length == 0 ? (source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n") : "";
        string fixedSource = SourceText.From(source).WithChanges(new TextChange(d.Location.SourceSpan, replacement)).ToString();
        Assert.Equal(before + replacement + after, fixedSource);
        Assert.Empty(await AnalyzeAsync(fixedSource));
    }

    /// <summary>
    /// コメント前後の空行を解析します。
    /// </summary>
    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source) =>
        LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new CommentSpacingAnalyzer());
}
