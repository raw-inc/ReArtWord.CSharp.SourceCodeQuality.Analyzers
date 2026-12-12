using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;

/// <summary>
/// メソッドがインターフェースの契約を実装しているか判定します。
/// </summary>
internal static class MethodContract
{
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
