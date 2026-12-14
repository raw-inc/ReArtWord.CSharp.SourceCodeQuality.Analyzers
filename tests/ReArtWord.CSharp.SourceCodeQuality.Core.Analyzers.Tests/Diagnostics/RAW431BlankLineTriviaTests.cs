using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 空行の検査を実行コード間の空白に限定できることを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW431BlankLineTriviaTests
{
    /// <summary>
    /// 文字列やコメントの内容を変更せず、直後の連続空行だけを報告します。
    /// </summary>
    [Theory]
    [InlineData("string text = \"\"\"\na\n\n\nb\n\"\"\";")]
    [InlineData("string text = $\"\"\"\n{1}\n\n\n{2}\n\"\"\";")]
    [InlineData("string text = @\"a\n\n\nb\";")]
    [InlineData("string text = $@\"a\n\n\n{2}\";")]
    [InlineData("/* 説明\n\n\n続き */")]
    [InlineData("#if NEVER\n\n\n#endif")]
    public async Task RAW431_文字列やコメントや無効コード内を除外する(string statement)
    {
        string body = "void Run()\n{\n" + statement + "\n\n/*診断位置*/  \n\n_ = 1;\n}";
        await VerifyAsync(body);
    }

    /// <summary>
    /// 実行単位が重なっても各空行を一度だけ報告します。
    /// </summary>
    [Theory]
    [InlineData("int Value { get {\n\n/*診断位置*/\nreturn 1;\n} }")]
    [InlineData("void Run() { void Local() {\n\n/*診断位置*/\n_ = 1;\n} Local(); }")]
    [InlineData("void Run() { System.Action a = () => {\n\n/*診断位置*/\n_ = 1;\n}; a(); }")]
    [InlineData("void Run() { if (true) {\n\n/*診断位置*/\n_ = 1;\n} }")]
    public async Task RAW431_入れ子の実行単位では重複しない(string body)
    {
        await VerifyAsync(body);
    }

    /// <summary>
    /// 実行コードではない部分の前後を合算しません。
    /// </summary>
    [Fact]
    public async Task RAW431_コメント前後の空行は独立して数える()
    {
        const string source = "class C { void M() {\n\n/* 説明\n\n\n続き */\n\n_ = 1;\n} }";
        Assert.Empty(await AnalyzeAsync(source));
    }

    /// <summary>
    /// LF と CRLF の両方で、2行目の先頭だけに報告することを確認します。
    /// </summary>
    private static async Task VerifyAsync(string body)
    {
        foreach (string newline in new[] { "\n", "\r\n" })
        {
            string marked = ("class C\n{\n" + body + "\n}").Replace("\n", newline, StringComparison.Ordinal);
            string source = DiagnosticLocationAssert.RemoveMarker(marked, out int start);
            var diagnostics = await AnalyzeAsync(source);
            Diagnostic diagnostic = Assert.Single(diagnostics);
            Assert.Equal("RAW431", diagnostic.Id);
            Assert.Equal(new TextSpan(start, 0), diagnostic.Location.SourceSpan);
            Assert.Equal(SourceText.From(source).Lines.GetLinePosition(start), diagnostic.Location.GetLineSpan().StartLinePosition);
        }
    }

    /// <summary>
    /// 構文と型を確認したうえで空行を解析します。
    /// </summary>
    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source) =>
        LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new ExecutableBlankLineAnalyzer());
}
