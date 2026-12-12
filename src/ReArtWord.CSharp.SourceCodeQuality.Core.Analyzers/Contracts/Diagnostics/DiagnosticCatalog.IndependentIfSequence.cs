using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// 独立したif文の連続に関する診断定義です。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// 独立したif文の連続を検出する診断IDです。
    /// </summary>
    public const string IndependentIfSequenceRuleId = "RAW466";

    /// <summary>
    /// 条件の整理や処理の共通化を提案します。
    /// </summary>
    public static readonly DiagnosticDescriptor IndependentIfSequenceRule = new(
        IndependentIfSequenceRuleId,
        "独立したif文の連続",
        "if 文が{0}個連続しています。条件の整理や処理の共通化を検討してください。",
        "可読性",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "ガード節を除く独立したif文が3つ以上続く場合に、条件の整理や処理の共通化を提案します.");
}
