using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// Task の保存と破棄を区別し、複数行の呼び出しの診断位置を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW511TaskResultLocationTests
{
    /// <summary>
    /// 名前がアンダースコアでも、値の保存先があれば破棄ではありません。
    /// </summary>
    [Theory]
    [InlineData("Task _; _ = Task.Delay(1); _.GetAwaiter().GetResult();")]
    [InlineData("Task pending; pending = Task.Delay(1); pending.GetAwaiter().GetResult();")]
    [InlineData("ValueTask _; _ = new ValueTask(Task.Delay(1)); _.GetAwaiter().GetResult();")]
    [InlineData("this.pending = Task.Delay(1);")]
    [InlineData("pending ??= Task.Delay(1);")]
    public async Task RAW511_変数やフィールドに保存した結果は報告しない(string body)
    {
        Assert.Empty(await AnalyzeAsync(body));
    }

    /// <summary>
    /// 複数行の引数やラムダを選択せず、実際に呼び出すメソッドを示します。
    /// </summary>
    [Theory]
    [InlineData("_ = Task./*診断位置*/Delay(\n    1);", "Delay")]
    [InlineData("Task./*診断位置*/Delay(\r\n    1);", "Delay")]
    [InlineData("_ = /*診断位置*/Run<int>(\n    1);", "Run")]
    [InlineData("this./*診断位置*/Run<int>(\n    1);", "Run")]
    [InlineData("_ = other?./*診断位置*/Run(\n    1);", "Run")]
    [InlineData("_ = (Task./*診断位置*/Delay(\n    1));", "Delay")]
    [InlineData("_ = Task./*診断位置*/Run(async () =>\n{\n    await Task.Yield();\n});", "Run")]
    [InlineData("_ = /*診断位置*/Task.Delay(1);", "Task.Delay(1)")]
    [InlineData("/*診断位置*/Task.Delay(1);", "Task.Delay(1)")]
    [InlineData("_ = /*診断位置*/pending;", "pending")]
    [InlineData("_ = /*診断位置*/Task.CompletedTask;", "Task.CompletedTask")]
    public async Task RAW511_実際に破棄した対象を示す(string marked, string expected)
    {
        ArgumentNullException.ThrowIfNull(expected);
        string source = DiagnosticLocationAssert.RemoveMarker(Wrap(marked), out int start);
        var diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new AsyncContractAnalyzer());
        Diagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW511", source, start, expected);
        Assert.Equal(SourceText.From(source).Lines.GetLinePosition(start), diagnostic.Location.GetLineSpan().StartLinePosition);
    }

    /// <summary>
    /// ジェネリックメソッドと、Task を格納するフィールドを含む検査用コードです。
    /// </summary>
    private static string Wrap(string body) => $$"""
        using System.Threading;
        using System.Threading.Tasks;
        class C
        {
            Task pending;
            Task Run<T>(T item, CancellationToken token = default) => Task.CompletedTask;
            void Save(C other)
            {
                {{body}}
            }
        }
        """;

    /// <summary>
    /// コンパイルできるコードに非同期処理の規則を適用します。
    /// </summary>
    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string body) =>
        LanguageVersionTestHelper.AnalyzeAsync(Wrap(body), LanguageVersion.Default, new AsyncContractAnalyzer());
}
