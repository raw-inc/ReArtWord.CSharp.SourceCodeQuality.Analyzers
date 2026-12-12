using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 変更後のレコード構造体が使える環境と、参照型のまま保持する条件を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW175RecordValueTypeAnalyzerTests
{
    /// <summary>
    /// 位置指定と自動プロパティの両方で型名だけを報告します。
    /// </summary>
    [Theory]
    [InlineData("internal sealed record /*診断位置*/Position(float X, float Y);")]
    [InlineData("internal sealed record class /*診断位置*/Position(long X, long Y);")]
    [InlineData("sealed record /*診断位置*/Position { public int X { get; init; } }")]
    [InlineData("class Container { private sealed record /*診断位置*/Position(int X); }")]
    [InlineData("sealed partial record /*診断位置*/Position(int X); partial record Position { public int Y { get; init; } }")]
    [InlineData("sealed record /*診断位置*/Position(int X); class Other { bool Same(Position x, Position y) => x == y; }")]
    public async Task RAW175_読み取り専用レコード構造体を提案する(string sample)
    {
        ArgumentNullException.ThrowIfNull(sample);
        string source = DiagnosticLocationAssert.RemoveMarker(sample, out int start);
        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, LanguageVersion.CSharp10, new RecordValueTypeAnalyzer());

        Diagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("設計", diagnostic.Descriptor.Category);
        Assert.Contains("readonly record struct", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW175", source, start, "Position");
    }

    /// <summary>
    /// 継承、書き換え、独自のコピーや等値性、参照型の意味を維持します。
    /// </summary>
    [Theory]
    [InlineData("public sealed record Position(int X);")]
    [InlineData("record Position(int X);")]
    [InlineData("record Base(int Id); sealed record Position(int X) : Base(X);")]
    [InlineData("sealed record Position { public int X { get; set; } }")]
    [InlineData("sealed record Position(System.Collections.Generic.List<int> Items);")]
    [InlineData("sealed record Position(int X) { public int Y { get; private set; } }")]
    [InlineData("sealed record Position(long X, long Y, long Z);")]
    [InlineData("sealed record Position<T>(T Value);")]
    [InlineData("sealed record Position(int X) { public override int GetHashCode() => 0; }")]
    [InlineData("sealed record Position(int X) { public bool Equals(Position other) => X == other.X; }")]
    [InlineData("sealed record Position(int X) { private Position(Position copy) { X = copy.X + 1; } }")]
    [InlineData("sealed record Position(int X) { public int Y { get; } = X > 0 ? X : throw new System.Exception(); }")]
    [InlineData("sealed record Position(int X); class Caller { object Test(Position p) => p; }")]
    [InlineData("sealed record Position(int X); class Caller { bool Test(Position p) => p == null; }")]
    [InlineData("sealed record Position(int X); class Caller { bool Test(Position p) => p is null; }")]
    [InlineData("sealed record Position(int X); class Caller { void Test(Position p, Position q) { p ??= q; } }")]
    [InlineData("sealed record Position(int X); class Holder<T> where T : class { } class Owner { Holder<Position> field; }")]
    [InlineData("sealed record Position(int X); class Caller { Position? Test(Position p) => p; }")]
    [InlineData("sealed record Position(int X); class Caller { void Test(Position p) { System.IEquatable<Position> x = p; } }")]
    [InlineData("sealed record Position(int X); class Caller { bool Test(Position p, Position q) => ReferenceEquals(p, q); }")]
    [InlineData("sealed record Position(int X); class Caller { void Test(Position p) { lock (p) { } } }")]
    [InlineData("sealed class Position { public int X { get; } }")]
    [InlineData("record struct Position(int X);")]
    [InlineData("readonly record struct Position(int X);")]
    public async Task RAW175_変更できない型や対象外の型を報告しない(string source)
    {
        Assert.Empty(await LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new RecordValueTypeAnalyzer()));
    }

    /// <summary>
    /// 言語バージョンとUnityの保存先は個別に判定します。
    /// </summary>
    [Theory]
    [InlineData(LanguageVersion.CSharp9, "Unity", "", 0)]
    [InlineData(LanguageVersion.CSharp9, "Default", "", 0)]
    [InlineData(LanguageVersion.CSharp10, "Unity", "", 1)]
    [InlineData(LanguageVersion.CSharp10, "Unity", "[SerializeReference] private Position value;", 0)]
    [InlineData(LanguageVersion.CSharp10, "Unity", "[SerializeField] private Position[] values;", 0)]
    [InlineData(LanguageVersion.CSharp10, "Default", "[SerializeField] private Position[] values;", 1)]
    public async Task RAW175_言語機能と保存互換性の両方を確認する(LanguageVersion version, string architecture, string field, int count)
    {
        string source = $$"""
            using UnityEngine;
            sealed record Position(float X, float Y);
            class Owner : ScriptableObject { {{field}} }
            """;
        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(
            source, new RecordValueTypeAnalyzer(), architecture, version: version);
        Assert.Equal(count, diagnostics.Length);
        Assert.All(diagnostics, static diagnostic => Assert.Equal("RAW175", diagnostic.Id));
    }

    /// <summary>
    /// 保存対象が確定しない場合もUnityでのシリアライズ指定を優先します。
    /// </summary>
    [Fact]
    public async Task RAW175_Unityの保存対象には提案しない()
    {
        const string source = "[System.Serializable] sealed record Position(int X);";
        Assert.Empty(await UnityTestCompilation.AnalyzeAsync(
            source, new RecordValueTypeAnalyzer(), version: LanguageVersion.CSharp10));
    }

    /// <summary>
    /// 通常クラスと共通の上限設定を利用し、アナライザーのテストや生成コードは除きます。
    /// </summary>
    [Theory]
    [InlineData("/repo/src/Position.cs", "24", 1)]
    [InlineData("/repo/src/Position.cs", "23", 0)]
    [InlineData("/repo/src/Position.cs", "0", 0)]
    [InlineData("/repo/tests/Position.cs", "24", 0)]
    [InlineData("/repo/src/Position.g.cs", "24", 0)]
    public async Task RAW175_サイズ上限と対象ファイルで判定する(string path, string limit, int count)
    {
        const string source = "sealed record Position(long X, long Y, long Z);";
        Dictionary<string, string> files = new()
        {
            ["App.csproj"] = $"<Project><RAW174MaxEstimatedStructSize>{limit}</RAW174MaxEstimatedStructSize></Project>",
        };
        IReadOnlyCollection<Diagnostic> diagnostics = await AnalyzerTestHelper.AnalyzeAsync(
            source, new RecordValueTypeAnalyzer(), path, "App", files);
        Assert.Equal(count, diagnostics.Count);
        Assert.All(diagnostics, static diagnostic => Assert.Equal("RAW175", diagnostic.Id));
    }

    /// <summary>
    /// 修正後も位置指定、値の比較、ハッシュ、分解を利用できることを確認します。
    /// </summary>
    [Fact]
    public async Task RAW175_修正後の値の比較と分解をコンパイルできる()
    {
        const string source = """
            internal readonly record struct Position(float X, float Y);
            public static class Example
            {
                public static bool Check()
                {
                    Position p = new(1, 2);
                    var (x, y) = p;
                    Position q = new(x, y);
                    return p == q && p.GetHashCode() == q.GetHashCode() && p != (q with { X = 3 });
                }
            }
            """;
        Assert.Empty(await LanguageVersionTestHelper.AnalyzeAsync(
            source, LanguageVersion.CSharp10, new RecordValueTypeAnalyzer()));
    }
}
