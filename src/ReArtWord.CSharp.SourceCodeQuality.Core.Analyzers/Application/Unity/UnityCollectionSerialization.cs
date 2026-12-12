using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Unity;

/// <summary>
/// Unityが保存するコレクションフィールドを判定します。
/// </summary>
internal sealed class UnityCollectionSerialization
{
    private readonly UnitySymbols unity;
    private readonly INamedTypeSymbol? serializeField;
    private readonly INamedTypeSymbol? serializeReference;
    private readonly INamedTypeSymbol? nonSerialized;
    private readonly INamedTypeSymbol? list;
    private readonly INamedTypeSymbol? dictionary;

    /// <summary>
    /// フィールドの属性とコレクションの型定義をコンパイルごとに取得します。
    /// </summary>
    /// <param name="compilation">解析対象のコンパイルです。</param>
    /// <param name="unity">参照先のUnityの型情報です。</param>
    public UnityCollectionSerialization(Compilation compilation, UnitySymbols unity)
    {
        this.unity = unity;
        serializeField = unity.GetEngineType("UnityEngine.SerializeField");
        serializeReference = unity.GetEngineType("UnityEngine.SerializeReference");
        nonSerialized = compilation.GetTypeByMetadataName("System.NonSerializedAttribute");
        list = compilation.GetTypeByMetadataName("System.Collections.Generic.List`1");

        // 辞書の保存に対応するUnityでは、辞書の表示設定用の属性も提供されます。
        if (unity.GetEngineType("UnityEngine.DictionaryDisplayAttribute") is not null)
        {
            dictionary = compilation.GetTypeByMetadataName("System.Collections.Generic.Dictionary`2");
        }
    }

    /// <summary>
    /// 宣言元の型、フィールドの属性、コレクションの要素型を照合します。
    /// </summary>
    /// <param name="field">検査するフィールドです。</param>
    /// <returns>Unityのシリアライズ対象なら <see langword="true" /> を返します。</returns>
    public bool IsSerialized(IFieldSymbol field)
    {
        INamedTypeSymbol owner = field.ContainingType;
        if (field.IsStatic || field.IsReadOnly || field.IsConst
            || !(unity.IsMonoBehaviour(owner) || unity.IsScriptableObject(owner) || owner.IsSerializable))
        {
            return false;
        }

        bool explicitlySerialized = false;
        bool byReference = false;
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

        if (field.DeclaredAccessibility != Accessibility.Public && !explicitlySerialized && !byReference)
        {
            return false;
        }

        if (field.Type is IArrayTypeSymbol { IsSZArray: true } array)
        {
            return IsSupportedElement(array.ElementType, byReference);
        }

        if (field.Type is not INamedTypeSymbol collection)
        {
            return false;
        }

        if (SymbolEqualityComparer.Default.Equals(collection.OriginalDefinition, list))
        {
            return IsSupportedElement(collection.TypeArguments[0], byReference);
        }

        // 辞書はpublicでもSerializeFieldの明示が必要です。
        return explicitlySerialized && !byReference
            && SymbolEqualityComparer.Default.Equals(collection.OriginalDefinition, dictionary)
            && IsSupportedElement(collection.TypeArguments[0], false)
            && IsSupportedElement(collection.TypeArguments[1], false);
    }

    /// <summary>
    /// Unityで保存できる単一の要素型か判定します。コンテナーの入れ子は対象外です。
    /// </summary>
    /// <param name="type">要素の型です。</param>
    /// <param name="byReference">SerializeReferenceの指定があるかどうかです。</param>
    /// <returns>指定した方式で保存できる場合は <see langword="true" /> を返します。</returns>
    private bool IsSupportedElement(ITypeSymbol type, bool byReference)
    {
        if (type is not INamedTypeSymbol element || element.IsRefLikeType
            || element.TypeKind is TypeKind.Error or TypeKind.Delegate)
        {
            return false;
        }

        if (unity.IsUnityObject(element))
        {
            return !byReference;
        }

        if (byReference)
        {
            return element.SpecialType == SpecialType.System_Object || element.TypeKind == TypeKind.Interface
                || (element.TypeKind == TypeKind.Class && !IsFrameworkType(element));
        }

        if (element.EnumUnderlyingType is { } underlying)
        {
            return underlying.SpecialType is not (SpecialType.System_Int64 or SpecialType.System_UInt64);
        }

        if (element.SpecialType is SpecialType.System_Boolean or SpecialType.System_Char or SpecialType.System_String
            or SpecialType.System_Byte or SpecialType.System_SByte or SpecialType.System_Int16 or SpecialType.System_UInt16
            or SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_UInt64
            or SpecialType.System_Single or SpecialType.System_Double)
        {
            return true;
        }

        if (element.IsSerializable && !element.IsAbstract && !IsFrameworkType(element))
        {
            return true;
        }

        return SymbolEqualityComparer.Default.Equals(element, unity.GetEngineType("UnityEngine.AnimationCurve"))
            || SymbolEqualityComparer.Default.Equals(element, unity.GetEngineType("UnityEngine.Gradient"));
    }

    /// <summary>
    /// .NET標準ライブラリのSerializable属性だけでUnityの保存対象と判定しないようにします。
    /// </summary>
    /// <param name="type">要素の型です。</param>
    /// <returns>標準ライブラリの型なら <see langword="true" /> を返します。</returns>
    private static bool IsFrameworkType(INamedTypeSymbol type)
    {
        string assembly = type.ContainingAssembly.Name;
        return assembly is "mscorlib" or "netstandard" or "System"
            || assembly.StartsWith("System.", StringComparison.Ordinal);
    }
}
