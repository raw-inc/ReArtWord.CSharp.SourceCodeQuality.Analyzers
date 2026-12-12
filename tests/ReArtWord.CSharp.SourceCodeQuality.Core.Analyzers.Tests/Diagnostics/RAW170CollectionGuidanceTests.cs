using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// コレクションの宣言と参照先に合わせた修正案を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW170CollectionGuidanceTests
{
    private const string ReferenceWithoutInit = """
        namespace System
        {
            public class Object { }
            public abstract class ValueType { }
            public abstract class Array { }
            public struct Void { }
            public struct Boolean { }
            public struct Int32 { }
            public sealed class String { }
        }
        """;

    /// <summary>
    /// initを使用できるプロパティだけにinitを案内します。
    /// </summary>
    /// <param name="version">言語バージョンです。</param>
    /// <param name="hasRuntimeType">参照先にIsExternalInitがあるかどうかです。</param>
    /// <param name="hasCompatibilityType">互換型を定義するかどうかです。</param>
    /// <param name="expectInit">initを案内するかどうかです。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData(LanguageVersion.CSharp7_3, false, false, false)]
    [InlineData(LanguageVersion.CSharp8, true, false, false)]
    [InlineData(LanguageVersion.CSharp8, false, true, false)]
    [InlineData(LanguageVersion.CSharp9, false, false, false)]
    [InlineData(LanguageVersion.CSharp9, false, true, true)]
    [InlineData(LanguageVersion.CSharp9, true, false, true)]
    [InlineData(LanguageVersion.Default, true, false, true)]
    public async Task RAW170_言語と参照先に応じてプロパティの修正案を選ぶ(
        LanguageVersion version, bool hasRuntimeType, bool hasCompatibilityType, bool expectInit)
    {
        string source = DiagnosticLocationAssert.RemoveMarker(
            "public class Target { public int[] /*診断位置*/Items { get; set; } }", out int start);
        if (hasCompatibilityType)
        {
            source += "namespace System.Runtime.CompilerServices { internal static class IsExternalInit { } }";
        }

        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, version, new CollectionReadonlyAnalyzer(), hasRuntimeType ? null : ReferenceWithoutInit);

        Diagnostic diagnostic = Assert.Single(diagnostics);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW170", source, start, "Items");
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        string message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("get-only", message, StringComparison.Ordinal);
        Assert.Equal(expectInit, message.Contains("init", StringComparison.Ordinal));
        Assert.DoesNotContain("readonly", message, StringComparison.Ordinal);
    }

    /// <summary>
    /// フィールドにはプロパティ用のアクセサーを案内しません。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW170_フィールドにはreadonlyを案内する()
    {
        const string source = "public class Target { public int[] Items; }";
        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, LanguageVersion.Default, new CollectionReadonlyAnalyzer());

        Diagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal("RAW170", diagnostic.Id);
        string message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("readonly", message, StringComparison.Ordinal);
        Assert.DoesNotContain("get-only", message, StringComparison.Ordinal);
        Assert.DoesNotContain("init", message, StringComparison.Ordinal);
    }
}
