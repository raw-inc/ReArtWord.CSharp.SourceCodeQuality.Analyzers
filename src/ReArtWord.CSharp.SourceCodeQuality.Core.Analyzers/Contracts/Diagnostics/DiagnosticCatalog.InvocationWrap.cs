using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Domain.Formatting;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// メソッド呼び出しの折り返しに関する診断定義です。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// 引数の不要な折り返しを検出する診断IDです。
    /// </summary>
    public const string InvocationWrapRuleId = "RAW468";

    /// <summary>
    /// 引数をまとめられる範囲に応じて、取り除く改行を示します。
    /// </summary>
    public static readonly DiagnosticDescriptor InvocationWrapRule = new(
        InvocationWrapRuleId,
        "メソッド呼び出しの不要な折り返し",
        "{0}",
        "可読性",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "メソッド呼び出しで1行にまとめられる引数の折り返しを検出します.");

    /// <summary>
    /// どの改行を取り除くかを示すメッセージを返します。
    /// </summary>
    internal static string InvocationWrapMessage(ListWrapKind kind) => kind switch
    {
        ListWrapKind.SingleLine => "メソッド名から「)」までを1行にまとめてください。",
        ListWrapKind.AfterOpen => "すべての引数を「(」の次の行にまとめてください。",
        _ => "この改行を削除し、前後の引数を同じ行にしてください。",
    };
}
