using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// 小さな不変クラスの値型化の診断定義です。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// 小さな不変クラスの値型化の診断IDです。
    /// </summary>
    public const string ClassValueTypeRuleId = "RAW174";

    /// <summary>
    /// 小さく不変で、参照の共有が不要なクラスに読み取り専用の構造体を提案します。
    /// </summary>
    public static readonly DiagnosticDescriptor ClassValueTypeRule = new(
        ClassValueTypeRuleId,
        "小さな不変クラスの値型化",
        "型 '{0}' は小さな不変データです。割り当てを減らすため、readonly struct を検討してください。",
        "設計",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "小さく不変で、参照の共有が不要なクラスに読み取り専用の構造体を提案します.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);
}
