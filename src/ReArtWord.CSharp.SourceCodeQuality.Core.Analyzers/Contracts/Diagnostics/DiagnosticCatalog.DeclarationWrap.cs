using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Domain.Formatting;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// メソッド宣言の折り返しに関する診断定義です。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// 仮引数の不要な折り返しを検出する診断IDです。
    /// </summary>
    public const string DeclarationWrapRuleId = "RAW469";

    /// <summary>
    /// 仮引数をまとめられる範囲に応じて、取り除く改行を示します。
    /// </summary>
    public static readonly DiagnosticDescriptor DeclarationWrapRule = new(
        DeclarationWrapRuleId,
        "メソッド宣言の不要な折り返し",
        "{0}",
        "可読性",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "メソッド宣言で1行にまとめられる仮引数の折り返しを検出します.");

    /// <summary>
    /// どの改行を取り除くかを示すメッセージを返します。
    /// </summary>
    internal static string DeclarationWrapMessage(ListWrapKind kind) => kind switch
    {
        ListWrapKind.SingleLine => "メソッド名から「)」までを1行にまとめてください。",
        ListWrapKind.AfterOpen => "すべての仮引数を「(」の次の行にまとめてください。",
        _ => "この改行を削除し、前後の仮引数を同じ行にしてください。",
    };
}
