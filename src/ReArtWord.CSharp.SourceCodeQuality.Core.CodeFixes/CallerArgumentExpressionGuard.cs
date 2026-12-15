using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;

/// <summary>
/// 呼び出し先で式の文字列が使われる範囲を、修正前の文書で判定します。
/// </summary>
internal sealed class CallerArgumentExpressionGuard(SemanticModel model, CancellationToken cancellationToken)
{
    private const string AttributeName = "System.Runtime.CompilerServices.CallerArgumentExpressionAttribute";

    // 一括修正で同じ呼び出しの引数を繰り返し解決しないよう、文書の処理中だけ保持します。
    private readonly Dictionary<SyntaxNode, ImmutableArray<TextSpan>> captures = [];

    /// <summary>
    /// 構文だけを扱う修正でも、呼び出し先は修正前の意味情報から判定します。
    /// </summary>
    public static async Task<CallerArgumentExpressionGuard?> CreateAsync(Document document, CancellationToken cancellationToken)
    {
        SemanticModel? model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        return model is null ? null : new CallerArgumentExpressionGuard(model, cancellationToken);
    }

    /// <summary>
    /// ラムダや別の呼び出しの内側も含め、文字列として渡される式の一部か確認します。
    /// </summary>
    public bool IsCaptured(SyntaxNode root, TextSpan span)
    {
        for (SyntaxNode? node = root.FindToken(span.Start).Parent; node is not null; node = node.Parent)
        {
            if (node is not (InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax or ConstructorInitializerSyntax
                or PrimaryConstructorBaseTypeSyntax or ElementAccessExpressionSyntax or ElementBindingExpressionSyntax
                or ImplicitElementAccessSyntax or AttributeSyntax))
            {
                continue;
            }

            if (!captures.TryGetValue(node, out ImmutableArray<TextSpan> ranges))
            {
                ranges = GetCapturedRanges(node);
                captures.Add(node, ranges);
            }

            foreach (TextSpan range in ranges)
            {
                // 長さ0の編集は式の内部への挿入だけが対象です。引数の前後の空白は文字列に含まれません。
                if (span.IsEmpty ? range.Start < span.Start && span.Start < range.End : range.OverlapsWith(span))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// 文字列の引数が省略された場合だけ、属性が指すパラメーターに対応する式を保護します。
    /// </summary>
    private ImmutableArray<TextSpan> GetCapturedRanges(SyntaxNode node)
    {
        IOperation? operation = model.GetOperation(node, cancellationToken);
        ImmutableArray<IArgumentOperation> arguments = operation switch
        {
            IInvocationOperation call => call.Arguments,
            IObjectCreationOperation creation => creation.Arguments,
            IPropertyReferenceOperation property => property.Arguments,
            IAttributeOperation { Operation: IObjectCreationOperation attribute } => attribute.Arguments,
            _ => [],
        };

        ImmutableArray<TextSpan>.Builder? ranges = null;
        foreach (IArgumentOperation argument in arguments)
        {
            if (GetCapturedParameterName(argument) is not { } name)
            {
                continue;
            }

            // 名前付き引数の順序や拡張メソッドのレシーバーも、実際の束縛に従います。
            foreach (IArgumentOperation source in arguments)
            {
                if (source.ArgumentKind == ArgumentKind.Explicit && source.Parameter?.Name == name)
                {
                    ranges ??= ImmutableArray.CreateBuilder<TextSpan>();
                    ranges.Add(source.Value.Syntax.Span);
                    break;
                }
            }
        }

        return ranges?.ToImmutable() ?? [];
    }

    /// <summary>
    /// コンパイラーが補った引数に対応する属性から、取得対象のパラメーター名を読み取ります。
    /// </summary>
    private static string? GetCapturedParameterName(IArgumentOperation argument)
    {
        if (argument is not { IsImplicit: true, ArgumentKind: ArgumentKind.DefaultValue, Parameter: { } parameter })
        {
            return null;
        }

        foreach (AttributeData attribute in parameter.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == AttributeName && attribute.ConstructorArguments.Length == 1)
            {
                return attribute.ConstructorArguments[0].Value as string;
            }
        }

        return null;
    }
}
