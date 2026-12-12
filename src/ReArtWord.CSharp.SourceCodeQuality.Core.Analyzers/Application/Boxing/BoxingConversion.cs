using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Boxing;

/// <summary>
/// コンパイラーが選択した変換の種類と、値型のまま呼べるオーバーロードを確認します。
/// </summary>
internal static class BoxingConversion
{
    /// <summary>
    /// 値が存在することを確認できるボックス化だけを返します。
    /// </summary>
    public static IOperation? GetValue(IOperation operation)
    {
        if (operation is not IConversionOperation conversion || !conversion.GetConversion().IsBoxing
            || conversion.Operand is not { Type.IsValueType: true } operand || operand.Syntax.IsMissing)
        {
            return null;
        }

        if (operand.Type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T)
        {
            return operand;
        }

        // nullableの値がないときは参照型のnullになるだけで、ボックスは作られません。
        return operand is IObjectCreationOperation { Arguments.Length: 1 }
            or IConversionOperation
            {
                Operand.Type: { IsValueType: true, OriginalDefinition.SpecialType: not SpecialType.System_Nullable_T },
                Conversion.IsNullable: true,
            }
            ? operand : null;
    }

    /// <summary>
    /// キャストを外した場合に、他の引数と戻り値の契約が同じ値型版を選択できるか再解決します。
    /// </summary>
    public static bool HasValueOverload(IConversionOperation conversion)
    {
        if (conversion.Syntax is not CastExpressionSyntax cast
            || conversion.Parent is not IArgumentOperation
            {
                Parameter: { RefKind: RefKind.None } parameter,
                Parent: IInvocationOperation { Syntax: InvocationExpressionSyntax invocation } call,
            }
            || GetValue(conversion) is not { } value
            || conversion.SemanticModel is not { } model)
        {
            return false;
        }

        InvocationExpressionSyntax replacement = invocation.ReplaceNode(cast, SyntaxFactory.ParenthesizedExpression(cast.Expression));
        SymbolInfo info = model.GetSpeculativeSymbolInfo(invocation.SpanStart, replacement, SpeculativeBindingOption.BindAsExpression);
        IMethodSymbol selected = call.TargetMethod;
        if (info.Symbol is not IMethodSymbol alternative
            || !SymbolEqualityComparer.Default.Equals(selected.ContainingType, alternative.ContainingType)
            || !SymbolEqualityComparer.Default.Equals(selected.ReturnType, alternative.ReturnType)
            || selected.IsStatic != alternative.IsStatic || selected.RefKind != alternative.RefKind
            || selected.Parameters.Length != alternative.Parameters.Length)
        {
            return false;
        }

        for (int index = 0; index < selected.Parameters.Length; index++)
        {
            IParameterSymbol original = selected.Parameters[index];
            IParameterSymbol other = alternative.Parameters[index];
            ITypeSymbol? expected = index == parameter.Ordinal ? value.Type : original.Type;
            if (other.IsParams || other.IsOptional || other.RefKind != original.RefKind
                || !SymbolEqualityComparer.Default.Equals(expected, other.Type))
            {
                return false;
            }
        }

        return true;
    }
}
