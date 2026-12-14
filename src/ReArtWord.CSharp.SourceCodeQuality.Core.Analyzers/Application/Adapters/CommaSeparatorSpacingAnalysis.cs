using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// カンマ区切りのSpaceを解析します。
/// </summary>
internal static class CommaSeparatorSpacingAnalysis
{
    /// <summary>
    /// カンマ区切りのSpaceを解析します。
    /// </summary>
    /// <param name="context">構文ノード解析コンテキストです。</param>
    /// <param name="compilationUnit">コンパイル単位です。</param>
    /// <param name="sourceText">ソーステキストです。</param>
    public static void Analyze(
        SyntaxNodeAnalysisContext context,
        CompilationUnitSyntax compilationUnit,
        SourceText sourceText)
    {
        foreach (SyntaxToken token in compilationUnit.DescendantTokens(descendIntoTrivia: false))
        {
            if (!token.IsKind(SyntaxKind.CommaToken) || IsNonSeparatorComma(token))
            {
                continue;
            }

            if (HasUnexpectedSpaceBefore(sourceText, token) || HasIncorrectSpaceAfter(sourceText, token))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticCatalog.CommaSeparatorSpacingRule,
                    token.GetLocation()));
            }
        }
    }

    /// <summary>
    /// カンマの直前に余分な空白があるか確認します。
    /// </summary>
    private static bool HasUnexpectedSpaceBefore(SourceText sourceText, SyntaxToken commaToken)
    {
        SyntaxToken previous = commaToken.GetPreviousToken();
        if (SpacingSyntaxHelper.IsMissingOrEndOfFile(previous)
            || !SpacingSyntaxHelper.IsSameLine(sourceText, previous.Span.End, commaToken.SpanStart))
        {
            return false;
        }

        string gap = SpacingSyntaxHelper.GetGapText(sourceText, previous.Span.End, commaToken.SpanStart);
        return gap.Length != 0 && SpacingSyntaxHelper.IsWhitespaceOnly(gap);
    }

    /// <summary>
    /// 同じ行に次の要素がある場合に、カンマの直後が半角スペース1個か確認します。
    /// </summary>
    private static bool HasIncorrectSpaceAfter(SourceText sourceText, SyntaxToken commaToken)
    {
        SyntaxToken next = commaToken.GetNextToken();
        if (SpacingSyntaxHelper.IsMissingOrEndOfFile(next) || IsClosingDelimiter(next)
            || !SpacingSyntaxHelper.IsSameLine(sourceText, commaToken.Span.End, next.SpanStart))
        {
            return false;
        }

        string gap = SpacingSyntaxHelper.GetGapText(sourceText, commaToken.Span.End, next.SpanStart);
        return gap != " " && SpacingSyntaxHelper.IsWhitespaceOnly(gap);
    }

    /// <summary>
    /// 区切り用途ではないカンマか判定します。
    /// </summary>
    /// <param name="token">対象トークンです。</param>
    /// <returns>区切り用途ではないカンマの場合は <see langword="true" /> を返します。</returns>
    private static bool IsNonSeparatorComma(SyntaxToken token)
    {
        return token.Parent is InterpolationAlignmentClauseSyntax
            || IsOmittedArrayRankComma(token);
    }

    /// <summary>
    /// 配列ランク指定の省略サイズカンマか判定します。
    /// </summary>
    /// <param name="token">対象トークンです。</param>
    /// <returns>配列ランク指定の省略サイズカンマの場合は <see langword="true" /> を返します。</returns>
    private static bool IsOmittedArrayRankComma(SyntaxToken token)
    {
        return token.Parent is ArrayRankSpecifierSyntax rankSpecifier
            && rankSpecifier.Sizes.All(static size => size.IsKind(SyntaxKind.OmittedArraySizeExpression));
    }

    /// <summary>
    /// 閉じ区切りトークンか判定します。
    /// </summary>
    /// <param name="token">対象トークンです。</param>
    /// <returns>閉じ区切りトークンの場合は <see langword="true" /> を返します。</returns>
    private static bool IsClosingDelimiter(SyntaxToken token)
    {
        return token.IsKind(SyntaxKind.CloseParenToken)
            || token.IsKind(SyntaxKind.CloseBracketToken)
            || token.IsKind(SyntaxKind.CloseBraceToken);
    }
}
