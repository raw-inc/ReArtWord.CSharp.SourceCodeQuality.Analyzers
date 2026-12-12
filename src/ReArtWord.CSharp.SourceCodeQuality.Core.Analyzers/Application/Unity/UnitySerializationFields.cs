using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Unity;

/// <summary>
/// Unityが保存するフィールドの宣言元と属性を照合します。
/// </summary>
internal sealed class UnitySerializationFields
{
    private readonly UnitySymbols unity;
    private readonly INamedTypeSymbol? serializeField;
    private readonly INamedTypeSymbol? serializeReference;
    private readonly INamedTypeSymbol? nonSerialized;

    /// <summary>
    /// 利用先が参照するシリアライズ属性を取得します。
    /// </summary>
    public UnitySerializationFields(Compilation compilation, UnitySymbols unity)
    {
        this.unity = unity;
        serializeField = unity.GetEngineType("UnityEngine.SerializeField");
        serializeReference = unity.GetEngineType("UnityEngine.SerializeReference");
        nonSerialized = compilation.GetTypeByMetadataName("System.NonSerializedAttribute");
    }

    /// <summary>
    /// Unityがフィールドを保存する可能性のある型かを判定します。
    /// </summary>
    public bool IsHost(INamedTypeSymbol type) =>
        type.IsSerializable || unity.IsMonoBehaviour(type) || unity.IsScriptableObject(type);

    /// <summary>
    /// フィールドの型を判定する前に、保存方法と対象外の指定を確認します。
    /// </summary>
    public bool IsIncluded(IFieldSymbol field, out bool explicitlySerialized, out bool byReference)
    {
        explicitlySerialized = false;
        byReference = false;
        if (field.IsStatic || field.IsReadOnly || field.IsConst)
        {
            return false;
        }

        foreach (AttributeData attribute in field.GetAttributes())
        {
            if (attribute.AttributeClass is not { } attributeType)
            {
                continue;
            }

            if (SymbolEqualityComparer.Default.Equals(attributeType, nonSerialized))
            {
                return false;
            }

            explicitlySerialized |= SymbolEqualityComparer.Default.Equals(attributeType, serializeField);
            byReference |= SymbolEqualityComparer.Default.Equals(attributeType, serializeReference);
        }

        return field.DeclaredAccessibility == Accessibility.Public || explicitlySerialized || byReference;
    }
}
