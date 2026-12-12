using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// Union型であることと、値型のケースにコンパイラー生成の格納処理を使うかどうかを判定します。
/// </summary>
internal sealed class UnionTypeInspector
{
    // Roslyn 4.13でも読み込めるように、新しいコンパイラーの公開APIは利用できる場合だけ取得します。
    private static readonly Func<ITypeSymbol, bool>? IsUnionType =
        (Func<ITypeSymbol, bool>?)typeof(ITypeSymbol).GetProperty("IsUnion")?.GetMethod?.CreateDelegate(typeof(Func<ITypeSymbol, bool>));

    private readonly INamedTypeSymbol unionAttribute;
    private readonly INamedTypeSymbol? unionInterface;
    private readonly INamedTypeSymbol? compilerGenerated;

    /// <summary>
    /// コンパイルの参照先から判定に使う型を取得します。
    /// </summary>
    /// <param name="compilation">解析対象のコンパイルです。</param>
    /// <param name="unionAttribute">Union型を示す属性です。</param>
    public UnionTypeInspector(Compilation compilation, INamedTypeSymbol unionAttribute)
    {
        this.unionAttribute = unionAttribute;
        unionInterface = compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.IUnion");
        compilerGenerated = compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.CompilerGeneratedAttribute");
    }

    /// <summary>
    /// コンパイラーの判定を使い、対応前のRoslynでは属性と公開メンバーの契約を確認します。
    /// </summary>
    /// <param name="type">検査する型です。</param>
    /// <returns>Union型であれば <see langword="true" /> を返します。</returns>
    public bool IsUnion(INamedTypeSymbol type)
    {
        if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct))
        {
            return false;
        }

        if (IsUnionType is not null)
        {
            return IsUnionType(type);
        }

        return HasAttribute(type, unionAttribute)
            && type.GetMembers("Value").OfType<IPropertySymbol>().Any(static property =>
                !property.IsStatic && property.Type.SpecialType == SpecialType.System_Object
                && property.GetMethod?.DeclaredAccessibility == Accessibility.Public)
            && type.InstanceConstructors.Any(static constructor =>
                constructor.DeclaredAccessibility == Accessibility.Public && constructor.Parameters.Length == 1);
    }

    /// <summary>
    /// 値型を受け取る生成済みコンストラクターを確認できた場合だけボックス化を案内します。
    /// </summary>
    /// <param name="type">型引数を適用したUnion型です。</param>
    /// <returns>標準の格納処理で値型を扱う場合は <see langword="true" /> を返します。</returns>
    public bool BoxesValueType(INamedTypeSymbol type)
    {
        if (!type.IsValueType || unionInterface is null || !type.Interfaces.Contains(unionInterface, SymbolEqualityComparer.Default))
        {
            return false;
        }

        foreach (IMethodSymbol constructor in type.InstanceConstructors)
        {
            if (constructor.Parameters.Length == 1 && constructor.Parameters[0].Type.IsValueType
                && (constructor.IsImplicitlyDeclared || (compilerGenerated is not null && HasAttribute(constructor, compilerGenerated))))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// シンボルに指定の属性が付いているか確認します。
    /// </summary>
    /// <param name="symbol">検査する型またはメンバーです。</param>
    /// <param name="attributeType">照合する属性の型です。</param>
    /// <returns>一致する属性があれば <see langword="true" /> を返します。</returns>
    private static bool HasAttribute(ISymbol symbol, INamedTypeSymbol attributeType)
    {
        return symbol.GetAttributes().Any(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, attributeType));
    }
}
