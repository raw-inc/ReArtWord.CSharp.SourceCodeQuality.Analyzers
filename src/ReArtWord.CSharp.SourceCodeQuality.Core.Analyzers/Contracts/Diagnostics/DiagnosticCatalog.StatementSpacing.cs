using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// 文と文の間に必要な空行の診断定義です。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// 複数行の初期化子やラムダで終わる文の後の空行を検査する診断IDです。
    /// </summary>
    public const string StatementSpacingRuleId = "RAW432";

    /// <summary>
    /// 次の文との間に空行がない場合に報告します。
    /// </summary>
    public static readonly DiagnosticDescriptor StatementSpacingRule = new(
        StatementSpacingRuleId,
        "複数行の初期化子やラムダで終わる文の後の空行",
        "複数行の初期化子やラムダで終わる文の後に、空行を1行入れてください。",
        "可読性",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "複数行の初期化子やブロック形式のラムダで終わる文と、次の文との間に空行を1行入れます.");
}
