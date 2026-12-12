using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// 解析対象の言語バージョンと型に合うnull判定の例を選びます。
/// </summary>
internal static class NullComparisonGuidance
{
    /// <summary>
    /// 比較演算子に対応する判定方法を取得します。
    /// </summary>
    /// <param name="context">構文ノードの解析コンテキストです。</param>
    /// <param name="comparison">nullとの比較式です。</param>
    /// <returns>診断に添える修正例です。</returns>
    public static string GetExample(SyntaxNodeAnalysisContext context, BinaryExpressionSyntax comparison)
    {
        LanguageVersion version = ((CSharpParseOptions)comparison.SyntaxTree.Options).LanguageVersion;
        ExpressionSyntax operand = comparison.Left.IsKind(SyntaxKind.NullLiteralExpression) ? comparison.Right : comparison.Left;
        ITypeSymbol? type = context.SemanticModel.GetTypeInfo(operand, context.CancellationToken).Type;
        bool negated = comparison.IsKind(SyntaxKind.NotEqualsExpression);

        if (type is null
            || type.IsValueType && type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T
            || version < LanguageVersion.CSharp8 && type.TypeKind == TypeKind.Pointer)
        {
            return "比較対象の型とnull判定の必要性を確認してください。";
        }

        // C# 7では参照型と確定しない型パラメーターにnull定数パターンを使えません。
        if (version < LanguageVersion.CSharp7
            || version < LanguageVersion.CSharp8 && type is ITypeParameterSymbol { IsReferenceType: false })
        {
            return negated ? "例: !object.ReferenceEquals(value, null)" : "例: object.ReferenceEquals(value, null)";
        }

        if (!negated)
        {
            return "例: value is null";
        }

        return version >= LanguageVersion.CSharp9 ? "例: value is not null" : "例: !(value is null)";
    }
}
