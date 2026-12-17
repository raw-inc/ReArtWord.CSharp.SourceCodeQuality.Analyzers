using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;

/// <summary>
/// 最後の引数が複数行の初期化子やラムダ本体で終わるとき、外側の初期化子の直前の空白を特定します。
/// </summary>
internal static class OuterInitializerLayout
{
    /// <summary>
    /// 引数を閉じる波括弧と丸括弧が同じ行にあり、初期化子まで空白しかない場合に限り、その範囲を返します。
    /// </summary>
    public static TextSpan? GetGap(BaseObjectCreationExpressionSyntax creation, CancellationToken cancellationToken)
    {
        if (creation.Initializer is not { } outer || !outer.IsKind(SyntaxKind.ObjectInitializerExpression)
            || creation.ArgumentList is not { Arguments.Count: > 0 } list
            || creation.ContainsDiagnostics || list.CloseParenToken.Span.End == outer.OpenBraceToken.SpanStart)
        {
            return null;
        }

        ExpressionSyntax argument = list.Arguments[list.Arguments.Count - 1].Expression;
        SyntaxToken close = argument.GetLastToken();

        // 式形式のラムダが初期化子を返す場合など、引数の一部にすぎない波括弧は除きます。
        SyntaxToken open = close.Parent switch
        {
            InitializerExpressionSyntax initializer when initializer.Parent == argument => initializer.OpenBraceToken,
            AnonymousObjectCreationExpressionSyntax anonymous when anonymous == argument => anonymous.OpenBraceToken,
            BlockSyntax block when block.Parent == argument && argument is LambdaExpressionSyntax => block.OpenBraceToken,
            _ => default,
        };
        if (open.RawKind == 0)
        {
            return null;
        }

        SourceText text = creation.SyntaxTree.GetText(cancellationToken);
        TextLine line = text.Lines.GetLineFromPosition(close.SpanStart);
        if (line.Span.Contains(open.SpanStart) || !line.Span.Contains(list.CloseParenToken.SpanStart)
            || !HasOnlyWhitespace(close, list.CloseParenToken)
            || !HasOnlyWhitespace(list.CloseParenToken, outer.OpenBraceToken))
        {
            return null;
        }

        return TextSpan.FromBounds(list.CloseParenToken.Span.End, outer.OpenBraceToken.SpanStart);
    }

    /// <summary>
    /// コメント、指示行、無効コードがどちらのトークンに付いていても除外します。
    /// </summary>
    private static bool HasOnlyWhitespace(SyntaxToken left, SyntaxToken right) =>
        left.TrailingTrivia.All(IsWhitespace) && right.LeadingTrivia.All(IsWhitespace);

    /// <summary>
    /// 空白と改行を判定します。
    /// </summary>
    private static bool IsWhitespace(SyntaxTrivia trivia) =>
        trivia.Kind() is SyntaxKind.WhitespaceTrivia or SyntaxKind.EndOfLineTrivia;
}
