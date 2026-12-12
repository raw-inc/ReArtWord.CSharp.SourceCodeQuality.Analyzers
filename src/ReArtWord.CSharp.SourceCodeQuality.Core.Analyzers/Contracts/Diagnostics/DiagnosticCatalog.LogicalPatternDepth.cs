using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// 論理パターンの階層の診断定義です。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// 論理パターンの階層の診断IDです。
    /// </summary>
    public const string LogicalPatternDepthRuleId = "RAW464";

    /// <summary>
    /// 論理パターンの階層を検査する規則です。
    /// </summary>
    public static readonly DiagnosticDescriptor LogicalPatternDepthRule = new(
        LogicalPatternDepthRuleId,
        "論理パターンの入れ子が深すぎます",
        "条件が4層以上にネストしています。条件を整理し、3層以内にしてください。",
        "可読性",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "論理パターンで括弧のネストが2段を超えた箇所を検出します.");
}
