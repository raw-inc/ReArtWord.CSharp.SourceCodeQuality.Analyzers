using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// 非同期契約Analyzerの診断位置を選択します。
/// </summary>
internal static class AsyncContractDiagnosticLocation
{
    /// <summary>
    /// 複数行の呼び出しは、引数やラムダ本体を含めずにメソッド名だけを示します。
    /// </summary>
    public static Location GetFireAndForgetLocation(ExpressionSyntax expression)
    {
        Location location = expression.GetLocation();
        FileLinePositionSpan lines = location.GetLineSpan();
        if (lines.StartLinePosition.Line == lines.EndLinePosition.Line)
        {
            return location;
        }

        while (expression is ParenthesizedExpressionSyntax or ConditionalAccessExpressionSyntax)
        {
            expression = expression is ParenthesizedExpressionSyntax grouped
                ? grouped.Expression
                : ((ConditionalAccessExpressionSyntax)expression).WhenNotNull;
        }

        if (expression is not InvocationExpressionSyntax invocation)
        {
            return location;
        }

        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax access => access.Name.Identifier.GetLocation(),
            MemberBindingExpressionSyntax binding => binding.Name.Identifier.GetLocation(),
            SimpleNameSyntax name => name.Identifier.GetLocation(),
            _ => invocation.Expression.GetLocation(),
        };
    }

    /// <summary>
    /// IAsyncEnumerable推奨診断の位置を取得します。
    /// </summary>
    /// <param name="methodDeclaration">メソッド宣言です。</param>
    /// <returns>診断位置です。</returns>
    public static Location GetAsyncEnumerableRecommendationLocation(MethodDeclarationSyntax methodDeclaration)
    {
        return methodDeclaration.ReturnType.GetLocation();
    }

    /// <summary>
    /// CancellationToken不足時の挿入位置を取得します。
    /// </summary>
    /// <param name="parameterList">パラメータリストです。</param>
    /// <returns>診断位置です。</returns>
    public static Location GetMissingCancellationTokenLocation(ParameterListSyntax parameterList)
    {
        return Location.Create(
            parameterList.SyntaxTree,
            new TextSpan(parameterList.CloseParenToken.SpanStart, 0));
    }

    /// <summary>
    /// CancellationToken引数違反の診断位置を取得します。
    /// </summary>
    /// <param name="parameter">違反パラメータです。</param>
    /// <returns>診断位置です。</returns>
    public static Location GetCancellationTokenParameterLocation(ParameterSyntax parameter)
    {
        return parameter.GetLocation();
    }
}
