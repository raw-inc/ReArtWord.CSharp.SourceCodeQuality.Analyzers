using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// コンストラクターの引数に続く初期化子の配置を定義します。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// 外側の初期化子の配置を検査する診断IDです。
    /// </summary>
    public const string OuterInitializerRuleId = "RAW467";

    /// <summary>
    /// 最後の引数が複数行の初期化子やラムダ本体で終わる場合に、閉じ丸括弧の直後の空白を検出します。
    /// </summary>
    public static readonly DiagnosticDescriptor OuterInitializerRule = new(
        OuterInitializerRuleId,
        "外側の初期化子の配置",
        "外側の初期化子の「{」は「)」の直後に置いてください。",
        "可読性",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);
}
