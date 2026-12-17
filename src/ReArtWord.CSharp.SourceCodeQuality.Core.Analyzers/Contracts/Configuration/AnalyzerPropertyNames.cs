namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Configuration;

/// <summary>
/// Analyzer追加設定のプロパティ名を定義します。
/// </summary>
internal static class AnalyzerPropertyNames
{
    /// <summary>
    /// 解析対象の環境を指定するプロパティ名です。
    /// </summary>
    public const string TargetArchitecture = "TargetArchitecture";

    /// <summary>
    /// RAW101のクラス行数上限プロパティ名です。
    /// </summary>
    public const string Raw101MaxClassLineCount = "RAW101MaxClassLineCount";

    /// <summary>
    /// RAW130のpartial class宣言数上限プロパティ名です。
    /// </summary>
    public const string Raw130MaxPartialClassDeclarationCount = "RAW130MaxPartialClassDeclarationCount";

    /// <summary>
    /// 値型への変更を提案するサイズの上限をバイト単位で指定します。
    /// </summary>
    public const string Raw174MaxEstimatedStructSize = "RAW174MaxEstimatedStructSize";

    /// <summary>
    /// RAW455の三項演算子条件数上限プロパティ名です。
    /// </summary>
    public const string Raw455TernaryConditionCountThreshold = "RAW455TernaryConditionCountThreshold";

    /// <summary>
    /// RAW456・RAW468・RAW469で全角1文字を半角何文字分として扱うかを指定するプロパティ名です。
    /// </summary>
    public const string Raw456FullWidthCharacterWidth = "RAW456FullWidthCharacterWidth";

    /// <summary>
    /// メソッド呼び出しの折り返しを省ける幅を指定します。
    /// </summary>
    public const string Raw468InvocationWrapThreshold = "RAW468InvocationWrapThreshold";

    /// <summary>
    /// メソッド宣言で仮引数の折り返しを省ける幅を指定します。
    /// </summary>
    public const string Raw469DeclarationWrapThreshold = "RAW469DeclarationWrapThreshold";

    /// <summary>
    /// RAW301のNoWarn許可IDリストプロパティ名です。
    /// </summary>
    public const string Raw301AllowedNoWarnIds = "RAW301AllowedNoWarnIds";
}
