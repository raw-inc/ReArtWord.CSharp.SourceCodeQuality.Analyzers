using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 暗黙のインターフェース実装で変更できない引数の扱いを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW510InterfaceContractTests
{
    /// <summary>
    /// 非同期の標準契約を実装するメソッドと、同名のオーバーロードを区別します。
    /// </summary>
    /// <param name="version">言語バージョンです。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData(LanguageVersion.CSharp8)]
    [InlineData(LanguageVersion.Default)]
    public async Task RAW510_非同期列挙子と破棄の暗黙実装は引数を変更しない(LanguageVersion version)
    {
        string source = DiagnosticLocationAssert.RemoveMarker("""
            using System.Collections.Generic;
            using System.Threading.Tasks;
            public sealed class Cursor : IAsyncEnumerator<int>
            {
                public int Current => 0;
                public ValueTask<bool> MoveNextAsync() => default;
                public ValueTask DisposeAsync() => default;
                public ValueTask DisposeAsync(int count/*診断位置*/) => default;
            }
            """, out int start);

        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, version, new AsyncContractAnalyzer());

        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(diagnostics).Severity);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW510", source, start, string.Empty);
    }

    /// <summary>
    /// 引数の並べ替えは求めず、実装契約を変えずに追加できる既定値は検査します。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW510_暗黙実装でも末尾のトークンの既定値は検査する()
    {
        string source = DiagnosticLocationAssert.RemoveMarker("""
            using System.Threading;
            using System.Threading.Tasks;
            public interface IReader<T>
            {
                Task<T> ReadAsync(CancellationToken token, T key);
                Task<T> ReadAsync(CancellationToken token);
            }
            public sealed class Reader : IReader<int>
            {
                public Task<int> ReadAsync(CancellationToken token, int key) => Task.FromResult(key);
                public Task<int> ReadAsync(/*診断位置*/CancellationToken token) => Task.FromResult(0);
            }
            """, out int start);

        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, LanguageVersion.Default, new AsyncContractAnalyzer());

        Assert.Single(diagnostics);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW510", source, start, "CancellationToken token");
    }

    /// <summary>
    /// インターフェースを実装しない同名の通常メソッドは検査します。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW510_通常のDisposeAsyncは検出する()
    {
        const string source = "public class Target { public System.Threading.Tasks.ValueTask DisposeAsync() => default; }";
        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, LanguageVersion.Default, new AsyncContractAnalyzer());

        Assert.Equal("RAW510", Assert.Single(diagnostics).Id);
    }
}
