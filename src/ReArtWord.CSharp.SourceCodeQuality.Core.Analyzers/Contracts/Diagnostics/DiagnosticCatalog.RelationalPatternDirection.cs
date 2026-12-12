using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// 関係パターンの比較方向の診断定義です。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// 関係パターンの比較方向の診断IDです。
    /// </summary>
    public const string RelationalPatternDirectionRuleId = "RAW462";

    /// <summary>
    /// 関係パターンの比較方向を検査する規則です。
    /// </summary>
    public static readonly DiagnosticDescriptor RelationalPatternDirectionRule = new(
        RelationalPatternDirectionRuleId,
        "関係パターンの比較方向",
        "比較の向きをそろえるため、小さい値を左に置いて '<' または '<=' で比較してください。",
        "可読性",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "関係パターンの > と >= に対し、小さい値を左に置く比較を提案します.");
}
