using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// Unityの保存先や属性と、解析対象外の一時データを区別します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW174UnityValueTypeTests
{
    /// <summary>
    /// フィールド側のシリアライズ指定を見て、直接参照、コレクション、インターフェースを区別します。
    /// </summary>
    [Theory]
    [InlineData("public Cell Value;", 0)]
    [InlineData("[SerializeField] private Cell value;", 0)]
    [InlineData("[SerializeReference] private Cell[] values;", 0)]
    [InlineData("[SerializeReference] private System.Collections.Generic.List<Cell> values;", 0)]
    [InlineData("[SerializeReference] private ICell value;", 0)]
    [InlineData("[field: SerializeField] public Cell Value { get; set; }", 0)]
    [InlineData("private Cell value;", 1)]
    [InlineData("[System.NonSerialized] public Cell Value;", 1)]
    [InlineData("public static Cell Value;", 1)]
    public async Task RAW174_保存先を区別する(string field, int count)
    {
        string source = $$"""
            using UnityEngine;
            interface ICell { }
            sealed class Cell : ICell { public int X { get; } }
            class Owner : MonoBehaviour { {{field}} }
            """;
        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(source, new ClassValueTypeAnalyzer());
        Assert.Equal(count, diagnostics.Length);
        Assert.All(diagnostics, static diagnostic =>
        {
            Assert.Equal("RAW174", diagnostic.Id);
            Assert.DoesNotContain("record", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        });
    }

    /// <summary>
    /// 判定にはプロジェクト設定と参照アセンブリの両方を使います。
    /// </summary>
    [Theory]
    [InlineData("Unity", false, 0)]
    [InlineData("Unity", true, 1)]
    [InlineData("Default", false, 1)]
    [InlineData(null, false, 1)]
    public async Task RAW174_通常の参照や同名の属性にUnityの例外を広げない(string? target, bool lookalike, int count)
    {
        const string source = """
            using UnityEngine;
            sealed class Cell { public int X { get; } }
            [System.Serializable] class Container { [SerializeReference] private Cell cell; }
            """;
        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(
            source, new ClassValueTypeAnalyzer(), target, lookalike);
        Assert.Equal(count, diagnostics.Length);
    }

    /// <summary>
    /// 保存用途の型を避け、同じファイル内の一時データには提案します。
    /// </summary>
    [Fact]
    public async Task RAW174_Unityのオブジェクトと保存対象を除く()
    {
        const string source = """
            sealed class Behaviour : UnityEngine.MonoBehaviour { public int Id { get; } }
            sealed class Asset : UnityEngine.ScriptableObject { public int Id { get; } }
            [System.Serializable] sealed class SaveData { public int Id { get; } }
            sealed class Temporary { public int Id { get; } }
            """;
        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(source, new ClassValueTypeAnalyzer());
        Assert.Single(diagnostics);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW174", source, source.IndexOf("Temporary", StringComparison.Ordinal), "Temporary");
    }
}
