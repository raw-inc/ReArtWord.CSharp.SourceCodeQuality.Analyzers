using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.ControlFlow;

/// <summary>
/// 整数または列挙型の変数と定数を比較する条件から、比較対象と値を取り出します。
/// </summary>
internal static class ExclusiveIfCondition
{
    /// <summary>
    /// 組み込みの等値比較と定数パターンを、定数を記述した側にかかわらず同じ形式で扱います。
    /// </summary>
    /// <param name="condition">if文の条件です。</param>
    /// <param name="value">比較する定数の値です。</param>
    /// <returns>比較対象のシンボルです。排他性を判断できない比較では null を返します。</returns>
    public static ISymbol? GetSubject(IOperation condition, out decimal value)
    {
        switch (condition)
        {
            case IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals, OperatorMethod: null, IsLifted: false } comparison:
                return comparison.LeftOperand.ConstantValue.HasValue
                    ? GetSubject(comparison.RightOperand, comparison.LeftOperand, out value)
                    : GetSubject(comparison.LeftOperand, comparison.RightOperand, out value);
            case IIsPatternOperation { Pattern: IConstantPatternOperation pattern } test:
                return GetSubject(test.Value, pattern.Value, out value);
            default:
                value = default;
                return null;
        }
    }

    /// <summary>
    /// プロパティの再評価や別名経由の変更を避けるため、値を直接保持する変数だけを対象にします。
    /// </summary>
    public static ISymbol? GetVariable(IOperation operation) => operation switch
    {
        ILocalReferenceOperation { Local: { RefKind: RefKind.None, IsConst: false } local } => local,
        IParameterReferenceOperation { Parameter.RefKind: RefKind.None } parameter => parameter.Parameter,
        _ => null,
    };

    /// <summary>
    /// 比較のための暗黙の整数拡張だけを取り除き、元の型で表せる定数か確認します。
    /// </summary>
    private static ISymbol? GetSubject(IOperation operand, IOperation constant, out decimal value)
    {
        value = default;
        if (constant.ConstantValue is not { HasValue: true, Value: { } number })
        {
            return null;
        }

        // 符号や幅の異なる整数、別名を持つ列挙値を、丸めや桁あふれなしで比較します。
        decimal? normalized = number switch
        {
            sbyte n => n,
            byte n => n,
            short n => n,
            ushort n => n,
            int n => n,
            uint n => n,
            long n => n,
            ulong n => n,
            char n => n,
            _ => null,
        };
        if (!normalized.HasValue)
        {
            return null;
        }

        if (operand is IConversionOperation { IsImplicit: true, Conversion.IsNumeric: true } promotion)
        {
            operand = promotion.Operand;
        }

        value = normalized.Value;
        ITypeSymbol? type = operand.Type;
        if (type is INamedTypeSymbol { EnumUnderlyingType: { } underlying })
        {
            type = underlying;
        }

        bool fits = type?.SpecialType switch
        {
            SpecialType.System_SByte => sbyte.MinValue <= value && value <= sbyte.MaxValue,
            SpecialType.System_Byte => byte.MinValue <= value && value <= byte.MaxValue,
            SpecialType.System_Int16 => short.MinValue <= value && value <= short.MaxValue,
            SpecialType.System_UInt16 or SpecialType.System_Char => ushort.MinValue <= value && value <= ushort.MaxValue,
            SpecialType.System_Int32 => int.MinValue <= value && value <= int.MaxValue,
            SpecialType.System_UInt32 => uint.MinValue <= value && value <= uint.MaxValue,
            SpecialType.System_Int64 => long.MinValue <= value && value <= long.MaxValue,
            SpecialType.System_UInt64 => ulong.MinValue <= value && value <= ulong.MaxValue,
            _ => false,
        };
        return fits ? GetVariable(operand) : null;
    }
}
