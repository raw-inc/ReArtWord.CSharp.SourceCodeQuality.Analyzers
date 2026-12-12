namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Configuration;

/// <summary>
/// コンパイルごとに指定する解析対象の環境です。
/// </summary>
internal enum TargetArchitecture
{
    /// <summary>
    /// 各規則の通常の判定を使います。
    /// </summary>
    Default,

    /// <summary>
    /// Unity向けの判定を使います。
    /// </summary>
    Unity,
}
