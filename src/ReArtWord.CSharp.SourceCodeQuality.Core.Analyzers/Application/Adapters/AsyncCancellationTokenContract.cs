using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// 非同期メソッドのCancellationToken契約違反位置を判定します。
/// </summary>
internal static class AsyncCancellationTokenContract
{
    /// <summary>
    /// CancellationToken契約違反の診断位置を取得します。
    /// </summary>
    /// <param name="method">検査するメソッドです。</param>
    /// <param name="methodDeclaration">メソッド宣言です。</param>
    /// <param name="location">診断位置です。</param>
    /// <returns>違反がある場合は <see langword="true" /> を返します。</returns>
    public static bool TryGetDiagnosticLocation(
        IMethodSymbol method,
        MethodDeclarationSyntax methodDeclaration,
        out Location? location)
    {
        location = null;
        SeparatedSyntaxList<ParameterSyntax> parameters = methodDeclaration.ParameterList.Parameters;
        if (method.Parameters.Length > 0 && IsCancellationTokenType(method.Parameters[method.Parameters.Length - 1].Type))
        {
            return TryGetLastTokenDiagnosticLocation(parameters[parameters.Count - 1], out location);
        }

        // 末尾の既定値は追加できますが、引数の追加や並べ替えは実装契約を変えてしまいます。
        if (MethodContract.ImplementsInterfaceMember(method))
        {
            return false;
        }

        foreach (IParameterSymbol parameter in method.Parameters)
        {
            if (IsCancellationTokenType(parameter.Type))
            {
                location = AsyncContractDiagnosticLocation.GetCancellationTokenParameterLocation(parameters[parameter.Ordinal]);
                return true;
            }
        }

        location = AsyncContractDiagnosticLocation.GetMissingCancellationTokenLocation(methodDeclaration.ParameterList);
        return true;
    }

    /// <summary>
    /// 最終CancellationTokenパラメータの違反位置を取得します。
    /// </summary>
    /// <param name="lastParameter">最終パラメータです。</param>
    /// <param name="location">診断位置です。</param>
    /// <returns>違反がある場合は <see langword="true" /> を返します。</returns>
    private static bool TryGetLastTokenDiagnosticLocation(ParameterSyntax lastParameter, out Location? location)
    {
        location = null;
        if (HasDefaultTokenValue(lastParameter))
        {
            return false;
        }

        location = AsyncContractDiagnosticLocation.GetCancellationTokenParameterLocation(lastParameter);
        return true;
    }

    /// <summary>
    /// CancellationToken型か判定します。
    /// </summary>
    /// <param name="typeSymbol">判定対象型です。</param>
    /// <returns>CancellationToken型の場合は <see langword="true" /> を返します。</returns>
    private static bool IsCancellationTokenType(ITypeSymbol? typeSymbol)
    {
        return typeSymbol?.ToDisplayString().Equals("System.Threading.CancellationToken", StringComparison.Ordinal) == true;
    }

    /// <summary>
    /// パラメータがdefault値を持つか判定します。
    /// </summary>
    /// <param name="parameter">パラメータ構文です。</param>
    /// <returns>default値を持つ場合は <see langword="true" /> を返します。</returns>
    private static bool HasDefaultTokenValue(ParameterSyntax parameter)
    {
        if (parameter.Default?.Value is LiteralExpressionSyntax literal
            && literal.IsKind(SyntaxKind.DefaultLiteralExpression))
        {
            return true;
        }

        return parameter.Default?.Value is DefaultExpressionSyntax;
    }
}
