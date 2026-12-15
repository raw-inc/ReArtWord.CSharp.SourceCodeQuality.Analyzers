using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;

/// <summary>
/// 補間式に改行を挿入できるかを診断とコード修正で共通に判定します。
/// </summary>
internal static class InterpolationLayout
{
    /// <summary>
    /// C# 10 以前は外側に通常の補間文字列が一つでもあると、改行により CS8967 が発生します。
    /// </summary>
    internal static bool CanInsertLineBreak(SyntaxNode node)
    {
        if (node.SyntaxTree.Options is not CSharpParseOptions { LanguageVersion: < LanguageVersion.CSharp11 })
        {
            return true;
        }

        return !node.Ancestors().OfType<InterpolationSyntax>().Any(static interpolation =>
            interpolation.Parent is InterpolatedStringExpressionSyntax text
            && text.StringStartToken.IsKind(SyntaxKind.InterpolatedStringStartToken));
    }
}
