using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// 小さな不変レコードの値型化の診断定義です。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// 小さな不変レコードの値型化の診断IDです。
    /// </summary>
    public const string RecordValueTypeRuleId = "RAW175";

    /// <summary>
    /// 小さく不変なレコードクラスに読み取り専用のレコード構造体を提案します。
    /// </summary>
    public static readonly DiagnosticDescriptor RecordValueTypeRule = new(
        RecordValueTypeRuleId,
        "小さな不変レコードの値型化",
        "小さなレコード型 '{0}' には、readonly record struct を検討してください。",
        "設計",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "小さく不変なレコードクラスに読み取り専用のレコード構造体を提案します.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);
}
