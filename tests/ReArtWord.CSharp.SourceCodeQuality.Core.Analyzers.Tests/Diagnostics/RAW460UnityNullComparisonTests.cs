using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// Unityのオブジェクト比較と通常のnull比較を区別できることを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW460UnityNullComparisonTests
{
    /// <summary>
    /// 左右の順序や派生型にかかわらず、実際に選ばれた演算子だけで判定します。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW460_Unityの比較演算子だけを除外する()
    {
        string source = DiagnosticLocationAssert.RemoveMarker("""
            using TargetObject = UnityEngine.GameObject;
            public class Target : UnityEngine.MonoBehaviour
            {
                bool Check(TargetObject a, UnityEngine.Transform b) =>
                    a != null && null == b && this == null && null != a && (object)b /*診断位置*/!= null;
            }
            """, out int start);

        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(source, new NullAndStringComparisonAnalyzer());

        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(diagnostics).Severity);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW460", source, start, "!=");
    }

    /// <summary>
    /// Unityの派生型が独自に定義した演算子は除外しません。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW460_派生型の独自演算子は検出する()
    {
        const string source = """
            public class Target : UnityEngine.Object
            {
                public static bool operator ==(Target a, Target b) => false;
                public static bool operator !=(Target a, Target b) => true;
                public bool Check() => this == null;
            }
            """;

        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(source, new NullAndStringComparisonAnalyzer());

        Assert.Equal("RAW460", Assert.Single(diagnostics).Id);
    }

    /// <summary>
    /// Unity指定とUnityの参照がそろわなければ通常の規則を適用します。
    /// </summary>
    /// <param name="architecture">解析対象の設定です。</param>
    /// <param name="useLookalike">別のライブラリを参照するかどうかです。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData(null, false)]
    [InlineData("Default", false)]
    [InlineData("Unity", true)]
    public async Task RAW460_設定や参照が異なる場合は除外しない(string? architecture, bool useLookalike)
    {
        const string source = "public class Target { bool Check(UnityEngine.GameObject value) => value != null; }";

        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(
            source, new NullAndStringComparisonAnalyzer(), architecture, useLookalike);

        Assert.Equal("RAW460", Assert.Single(diagnostics).Id);
    }
}
