using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// 論理パターンの括弧の診断定義です。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// 論理パターンの括弧の診断IDです。
    /// </summary>
    public const string MixedLogicalPatternRuleId = "RAW463";

    /// <summary>
    /// 論理パターンの括弧を検査する規則です。
    /// </summary>
    public static readonly DiagnosticDescriptor MixedLogicalPatternRule = new(
        MixedLogicalPatternRuleId,
        "論理パターンのまとまりが不明確",
        "'and' と 'or' が混在しています。条件のまとまりを括弧で明示してください。",
        "可読性",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "andとorが混在する論理パターンで、括弧のないandのまとまりを検出します.");
}
