using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

/// <summary>
/// エントリーポイントの宣言に関する診断定義です。
/// </summary>
internal static partial class DiagnosticCatalog
{
    /// <summary>
    /// 最上位レベルのステートメントを検出する診断IDです。
    /// </summary>
    public const string TopLevelStatementRuleId = "RAW153";

    /// <summary>
    /// アプリケーションの起動処理を Main メソッドに明示するよう求めます。
    /// </summary>
    public static readonly DiagnosticDescriptor TopLevelStatementRule = new(
        TopLevelStatementRuleId,
        "最上位レベルのステートメントの禁止",
        "最上位レベルのステートメントを使わず、起動処理を Main メソッドに記述してください。",
        "設計",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "実行可能な C# プロジェクトでは、起動処理を明示的な Main メソッドに記述します.");
}
