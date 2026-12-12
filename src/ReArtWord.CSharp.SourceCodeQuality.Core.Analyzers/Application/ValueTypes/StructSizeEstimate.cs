using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.ValueTypes;

/// <summary>
/// クラスを値型として格納した場合の占有幅を見積もります。参照先やオブジェクトヘッダーは含めません。
/// </summary>
internal static class StructSizeEstimate
{
    /// <summary>
    /// インスタンスの配置を推定でき、末尾の余白も含めて上限に収まるかを調べます。
    /// </summary>
    /// <param name="type">変更を検討する型です。</param>
    /// <param name="platform">対象プラットフォームです。</param>
    /// <param name="limit">サイズの上限です。</param>
    /// <returns>データを持ち、上限以内なら true を返します。</returns>
    public static bool Fits(INamedTypeSymbol type, Platform platform, int limit)
    {
        // Any CPUでは参照の幅を過小評価しないよう、64ビットで実行する場合を想定します。
        int pointerSize = platform is Platform.X86 or Platform.Arm ? 4 : 8;
        HashSet<INamedTypeSymbol> path = new(SymbolEqualityComparer.Default);
        return MeasureFields(type, path, pointerSize, limit).Size > 0;
    }

    /// <summary>
    /// 自動プロパティは保持用フィールドだけを数え、各フィールドの開始位置を揃えます。
    /// </summary>
    private static (int Size, int Alignment) MeasureFields(
        INamedTypeSymbol type,
        HashSet<INamedTypeSymbol> path,
        int pointerSize,
        int limit)
    {
        if (!path.Add(type.OriginalDefinition)
            || type.GetAttributes().Any(static attribute => attribute.AttributeClass?.ToDisplayString() is
                "System.Runtime.InteropServices.StructLayoutAttribute" or "System.Runtime.CompilerServices.InlineArrayAttribute"))
        {
            return default;
        }

        long size = 0;
        int alignment = 1;
        foreach (ISymbol member in type.GetMembers())
        {
            if (member is not IFieldSymbol field || field.IsStatic)
            {
                continue;
            }

            (int width, int boundary) = MeasureField(field.Type, path, pointerSize, limit);
            if (width == 0 || field.IsFixedSizeBuffer || field.RefKind != RefKind.None)
            {
                return default;
            }

            alignment = Math.Max(alignment, boundary);
            size = Align(size, boundary) + width;
            if (size > limit)
            {
                return default;
            }
        }

        path.Remove(type.OriginalDefinition);
        size = Align(size, alignment);
        return size <= limit ? ((int)size, alignment) : default;
    }

    /// <summary>
    /// フィールドの幅と配置境界を求めます。定義が見えない型のサイズは推測しません。
    /// </summary>
    private static (int Size, int Alignment) MeasureField(
        ITypeSymbol type,
        HashSet<INamedTypeSymbol> path,
        int pointerSize,
        int limit)
    {
        if (type is not INamedTypeSymbol named || named.TypeKind == TypeKind.Error || path.Contains(named.OriginalDefinition))
        {
            return default;
        }

        if (named.IsReferenceType || named.SpecialType is SpecialType.System_IntPtr or SpecialType.System_UIntPtr)
        {
            return (pointerSize, pointerSize);
        }

        if (named.EnumUnderlyingType is { } underlying)
        {
            return MeasureField(underlying, path, pointerSize, limit);
        }

        if (named.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
        {
            (int size, int alignment) = MeasureField(named.TypeArguments[0], path, pointerSize, limit);
            return size > limit - alignment ? default : (size + alignment, alignment);
        }

        return named.SpecialType switch
        {
            SpecialType.System_Boolean or SpecialType.System_SByte or SpecialType.System_Byte => (1, 1),
            SpecialType.System_Char or SpecialType.System_Int16 or SpecialType.System_UInt16 => (2, 2),
            SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Single => (4, 4),
            SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Double or SpecialType.System_DateTime => (8, 8),
            SpecialType.System_Decimal => (16, 8),
            _ when named.Locations.Any(static location => location.IsInSource) => MeasureFields(named, path, pointerSize, limit),
            _ => named.ToDisplayString() switch
            {
                "System.Guid" => (16, 4),
                "System.DateOnly" => (4, 4),
                "System.TimeOnly" or "System.TimeSpan" => (8, 8),
                "System.DateTimeOffset" => (16, 8),
                _ => default,
            },
        };
    }

    /// <summary>
    /// 次の配置境界まで切り上げます。
    /// </summary>
    private static long Align(long size, int alignment) => (size + alignment - 1) / alignment * alignment;
}
