using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// 開き波括弧の配置に関する診断定義です。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// 開き波括弧の配置に関する診断IDです。
    /// </summary>
    public const string BlockOpenBracePlacementRuleId = "RAW452";

    /// <summary>
    /// 開き波括弧を次の行に置く場合のメッセージです。
    /// </summary>
    public const string OpenBraceNewLineMessage = "開き波括弧を次の行に置いてください。";

    /// <summary>
    /// 折り返した仮引数リストに開き波括弧を続ける場合のメッセージです。
    /// </summary>
    public const string OpenBraceAfterParametersMessage = "仮引数を折り返した場合は、開き波括弧を閉じ丸括弧の直後に置いてください。";

    /// <summary>
    /// 仮引数リストの折り返しに応じて開き波括弧の位置を案内します。
    /// </summary>
    public static readonly DiagnosticDescriptor BlockOpenBracePlacementRule = new(
        BlockOpenBracePlacementRuleId,
        "開き波括弧の配置",
        "{0}",
        "可読性",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "開き波括弧は次の行に置きます。メソッドの仮引数を折り返し、制約句を挟まずに本体が続く場合だけ、閉じ丸括弧の直後に置きます.");
}
