using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Boxing;

/// <summary>
/// ローカル変数に書き込む値型が一種類で、格納先の型を変更できる場合だけ変換元を保持します。
/// </summary>
internal sealed class LocalBoxingStorage
{
    private readonly bool collection;
    private List<IOperation>? values;

    /// <summary>
    /// 単一の値とコレクションでは参照の用途が異なるため、格納先を区別します。
    /// </summary>
    private LocalBoxingStorage(bool collection)
    {
        this.collection = collection;
    }

    /// <summary>
    /// ボックス化の候補になる値の一覧です。
    /// </summary>
    public IEnumerable<IOperation> Values => values ?? Enumerable.Empty<IOperation>();

    /// <summary>
    /// ローカルで管理する変数、一次元配列、Listの初期値を確認します。
    /// </summary>
    public static LocalBoxingStorage? TryCreate(IVariableDeclaratorOperation declaration, INamedTypeSymbol? list)
    {
        ITypeSymbol type = declaration.Symbol.Type;
        if (declaration.Symbol.RefKind != RefKind.None)
        {
            return null;
        }

        IOperation? initial = declaration.Initializer?.Value;
        if (CanBoxInto(type))
        {
            LocalBoxingStorage single = new(false);
            return initial is null || single.Add(initial) ? single : null;
        }

        bool array = type is IArrayTypeSymbol { IsSZArray: true } vector && CanBoxInto(vector.ElementType);
        if (!array && !(type is INamedTypeSymbol named && named.TypeArguments.Length == 1
            && SymbolEqualityComparer.Default.Equals(named.OriginalDefinition, list) && CanBoxInto(named.TypeArguments[0])))
        {
            return null;
        }

        // 外部から受け取ったコレクションには、別の型の値が含まれている可能性があります。
        LocalBoxingStorage storage = new(true);
        return initial is not null && storage.InitializeCollection(initial) ? storage : null;
    }

    /// <summary>
    /// 一つでも型を限定できない書き込みや外部への受け渡しがあれば、変数全体を候補から外します。
    /// </summary>
    public bool Observe(ILocalReferenceOperation reference)
    {
        if (!collection)
        {
            return ObserveValue(reference);
        }

        switch (reference.Parent)
        {
            case IInvocationOperation call when call.Instance == reference:
                return AddArgument(call);
            case IPropertyReferenceOperation property when property.Instance == reference:
                return property.Property.IsIndexer ? ObserveValue(property) : property.Property.Name is "Count" or "Capacity" or "Length";
            case IArrayElementReferenceOperation element when element.ArrayReference == reference:
                return ObserveValue(element);
            default:
                return false;
        }
    }

    /// <summary>
    /// 値の代入、破棄、元の型への取り出しなど格納形式に依存しない使い方に限定します。
    /// </summary>
    private bool ObserveValue(IOperation slot)
    {
        return slot.Parent switch
        {
            ISimpleAssignmentOperation { Parent: IExpressionStatementOperation } assignment
                when assignment.Target == slot => Add(assignment.Value),
            ISimpleAssignmentOperation { Target: IDiscardOperation } => true,
            IInvocationOperation call when call.Instance == slot =>
                call.Arguments.IsEmpty && call.TargetMethod.Name is "ToString" or "GetHashCode",
            IConversionOperation conversion when values is not null =>
                SymbolEqualityComparer.Default.Equals(values[0].Type, conversion.Type),
            _ => false,
        };
    }

    /// <summary>
    /// 既存データを受け取るコンストラクターと、異なる型を混在させる初期化子は除外します。
    /// </summary>
    private bool InitializeCollection(IOperation operation)
    {
        // ターゲット型を使う new() やコレクション式には暗黙の変換が付くことがあります。
        if (operation is IConversionOperation { IsImplicit: true, Conversion.IsUserDefined: false } conversion)
        {
            operation = conversion.Operand;
        }

        switch (operation)
        {
            case IArrayCreationOperation array:
                return array.Initializer is null || AddElements(array.Initializer.ElementValues);
            case IObjectCreationOperation creation when creation.Arguments.IsEmpty
                || creation.Arguments.Length == 1 && creation.Arguments[0].Parameter?.Type.SpecialType == SpecialType.System_Int32:
                if (creation.Initializer is not null)
                {
                    foreach (IOperation item in creation.Initializer.Initializers)
                    {
                        if (item is not IInvocationOperation call || !AddArgument(call))
                        {
                            return false;
                        }
                    }
                }

                return true;
            case ICollectionExpressionOperation expression:
                return AddElements(expression.Elements);
            default:
                return false;
        }
    }

    /// <summary>
    /// 配列初期化子またはコレクション式のすべての要素を確認します。
    /// </summary>
    private bool AddElements(ImmutableArray<IOperation> elements)
    {
        foreach (IOperation element in elements)
        {
            if (!Add(element))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Listの要素を追加するときは、名前付き引数の並びに依存せず対象を求めます。
    /// </summary>
    private bool AddArgument(IInvocationOperation call)
    {
        if (call.TargetMethod.IsExtensionMethod || call.TargetMethod.Name is not ("Add" or "Insert"))
        {
            return false;
        }

        foreach (IArgumentOperation argument in call.Arguments)
        {
            if (argument.Parameter?.Ordinal == call.TargetMethod.Parameters.Length - 1)
            {
                return Add(argument.Value);
            }
        }

        return false;
    }

    /// <summary>
    /// 同じ値型を直接格納できる場合だけ変換元を追加します。
    /// </summary>
    private bool Add(IOperation operation)
    {
        if (BoxingConversion.GetValue(operation) is not { } value
            || values is not null && !SymbolEqualityComparer.Default.Equals(values[0].Type, value.Type))
        {
            return false;
        }

        values ??= [];
        values.Add(value);
        return true;
    }

    /// <summary>
    /// 値型からボックス化で変換できる格納先かを調べます。
    /// </summary>
    private static bool CanBoxInto(ITypeSymbol type) =>
        type.TypeKind == TypeKind.Interface || type.SpecialType is SpecialType.System_Object or SpecialType.System_ValueType or SpecialType.System_Enum;
}
