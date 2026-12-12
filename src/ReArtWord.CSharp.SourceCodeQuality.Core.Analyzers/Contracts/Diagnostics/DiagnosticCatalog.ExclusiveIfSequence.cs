using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// 同じ値に対する排他的なif文の診断定義です。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// 排他的なif文の連続を検出する診断IDです。
    /// </summary>
    public const string ExclusiveIfSequenceRuleId = "RAW465";

    /// <summary>
    /// 同じ値に対する排他的なif文をswitchにまとめるよう求めます。
    /// </summary>
    public static readonly DiagnosticDescriptor ExclusiveIfSequenceRule = new(
        ExclusiveIfSequenceRuleId,
        "排他的なif文の連続",
        "同じ値に対する排他的な条件が{0}個連続しています。{1}にまとめてください。",
        "可読性",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "同じ値に対する排他的なif文が3つ以上連続する場合は、switchにまとめてください.");
}
