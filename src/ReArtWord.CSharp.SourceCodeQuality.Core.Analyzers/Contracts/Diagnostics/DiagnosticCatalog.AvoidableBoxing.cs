using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// 回避可能なボックス化の診断定義です。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// 回避可能なボックス化の診断IDです。
    /// </summary>
    public const string AvoidableBoxingRuleId = "RAW177";

    /// <summary>
    /// ローカル変数への格納や引数の受け渡しで回避できるボックス化を検出します。
    /// </summary>
    public static readonly DiagnosticDescriptor AvoidableBoxingRule = new(
        AvoidableBoxingRuleId,
        "回避可能なボックス化",
        "値型 '{0}' がボックス化されます。値型のまま扱える方法を検討してください。",
        "パフォーマンス",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "ローカル変数への格納や引数の受け渡しで回避できるボックス化を検出します.");
}
