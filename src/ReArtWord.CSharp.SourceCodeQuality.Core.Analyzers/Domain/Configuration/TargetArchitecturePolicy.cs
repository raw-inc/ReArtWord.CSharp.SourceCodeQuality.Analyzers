using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Configuration;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Domain.Configuration;

/// <summary>
/// TargetArchitectureに指定できる名前を判定します。
/// </summary>
internal static class TargetArchitecturePolicy
{
    /// <summary>
    /// 明示的なDefaultと、上書きに使えない値を区別します。
    /// </summary>
    /// <param name="value">設定値です。</param>
    /// <returns>指定された解析対象です。未指定または未定義の値なら <see langword="null" /> を返します。</returns>
    public static TargetArchitecture? Parse(string? value)
    {
        if (string.Equals(value, nameof(TargetArchitecture.Default), StringComparison.OrdinalIgnoreCase))
        {
            return TargetArchitecture.Default;
        }

        if (string.Equals(value, nameof(TargetArchitecture.Unity), StringComparison.OrdinalIgnoreCase))
        {
            return TargetArchitecture.Unity;
        }

        return null;
    }
}
