using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;

/// <summary>
/// メソッドの名前や引数を変更できない契約を判定します。
/// </summary>
internal static class MethodContract
{
    /// <summary>
    /// 同名のメソッドを除外しないよう、コンパイラーが選んだ起動メソッドと照合します。
    /// </summary>
    /// <param name="method">検査するメソッドです。</param>
    /// <param name="compilation">起動クラスの指定を含むコンパイルです。</param>
    /// <param name="cancellationToken">キャンセルの通知です。</param>
    /// <returns>実際のエントリーポイントなら <see langword="true" /> を返します。</returns>
    public static bool IsEntryPoint(IMethodSymbol method, Compilation compilation, CancellationToken cancellationToken)
    {
        if (!method.IsStatic || method.Name != "Main")
        {
            return false;
        }

        IMethodSymbol? entry = compilation.GetEntryPoint(cancellationToken);
        return SymbolEqualityComparer.Default.Equals(
            entry?.PartialDefinitionPart ?? entry,
            method.PartialDefinitionPart ?? method);
    }

    /// <summary>
    /// 同名のオーバーロードと区別し、実際の実装先をシンボルで照合します。
    /// </summary>
    /// <param name="method">検査するメソッドです。</param>
    /// <returns>明示実装または暗黙実装なら <see langword="true" /> を返します。</returns>
    public static bool ImplementsInterfaceMember(IMethodSymbol method)
    {
        if (!method.ExplicitInterfaceImplementations.IsEmpty)
        {
            return true;
        }

        if (method.DeclaredAccessibility != Accessibility.Public)
        {
            return false;
        }

        INamedTypeSymbol type = method.ContainingType;
        foreach (INamedTypeSymbol contract in type.AllInterfaces)
        {
            foreach (ISymbol member in contract.GetMembers(method.Name))
            {
                if (member is IMethodSymbol candidate
                    && candidate.Arity == method.Arity
                    && candidate.Parameters.Length == method.Parameters.Length
                    && SymbolEqualityComparer.Default.Equals(
                        type.FindImplementationForInterfaceMember(candidate),
                        method.PartialDefinitionPart ?? method))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
