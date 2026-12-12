using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Unity;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.ValueTypes;

/// <summary>
/// Unityが保存するフィールドの宣言元から、値型に変更できない参照先を収集します。
/// </summary>
internal sealed class UnityStoredTypes
{
    private readonly ConcurrentDictionary<INamedTypeSymbol, byte> types = new(SymbolEqualityComparer.Default);
    private readonly UnitySerializationFields fields;
    private readonly INamedTypeSymbol? list;

    /// <summary>
    /// 同名の利用者定義を除くため、実際の参照先から属性を解決します。
    /// </summary>
    public UnityStoredTypes(UnitySymbols unity, Compilation compilation)
    {
        fields = new UnitySerializationFields(compilation, unity);
        list = compilation.GetTypeByMetadataName("System.Collections.Generic.List`1");
    }

    /// <summary>
    /// 保存対象のフィールドを調べ、配列とリストでは要素型を記録します。
    /// </summary>
    public void Collect(INamedTypeSymbol owner)
    {
        if (!fields.IsHost(owner))
        {
            return;
        }

        foreach (ISymbol member in owner.GetMembers())
        {
            if (member is not IFieldSymbol field || !fields.IsIncluded(field, out _, out bool byReference))
            {
                continue;
            }

            ITypeSymbol type = field.Type switch
            {
                IArrayTypeSymbol array => array.ElementType,
                INamedTypeSymbol named when SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, list) =>
                    named.TypeArguments[0],
                _ => field.Type,
            };
            if (type is INamedTypeSymbol target && (target.TypeKind != TypeKind.Interface || byReference))
            {
                types.TryAdd(target.OriginalDefinition, 0);
            }
        }
    }

    /// <summary>
    /// インターフェースを通して保持される実装型も対象にします。
    /// </summary>
    public bool Contains(INamedTypeSymbol type) =>
        types.ContainsKey(type) || type.AllInterfaces.Any(contract => types.ContainsKey(contract.OriginalDefinition));
}
