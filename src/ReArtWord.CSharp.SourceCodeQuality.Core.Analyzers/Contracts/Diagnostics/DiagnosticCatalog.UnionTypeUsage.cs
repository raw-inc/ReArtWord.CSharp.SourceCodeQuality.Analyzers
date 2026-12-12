using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// Union型の使用の診断定義です。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// Union型の使用の診断IDです。
    /// </summary>
    public const string UnionTypeUsageRuleId = "RAW173";

    /// <summary>
    /// Union型の使用を検査する規則です。
    /// </summary>
    public static readonly DiagnosticDescriptor UnionTypeUsageRule = new(
        UnionTypeUsageRuleId,
        "Union 型の使用は非推奨です",
        "Union 型 '{0}' は非推奨です。{1}",
        "設計",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Union型の宣言と使用を検出し、既定値の扱いが明確な設計を推奨します.");

    /// <summary>
    /// コンパイラーが生成する値型のケースに対する案内です。
    /// </summary>
    public const string UnionBoxingGuidance = "値型の格納時にボックス化、取得時にアンボックス化が発生します。";

    /// <summary>
    /// 格納方法に依存しない案内です。
    /// </summary>
    public const string UnionDesignGuidance = "状態を明示できる型を検討してください。";
}
