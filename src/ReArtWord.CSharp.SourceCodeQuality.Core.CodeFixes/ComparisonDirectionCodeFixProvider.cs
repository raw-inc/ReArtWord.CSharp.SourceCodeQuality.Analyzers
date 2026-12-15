using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.Operations;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;

/// <summary>
/// 評価順に依存しない組み込み数値比較だけを、小さい値を左に置く向きに揃えます。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ComparisonDirectionCodeFixProvider)), Shared]
public sealed class ComparisonDirectionCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW451"];

    /// <inheritdoc />
    public override FixAllProvider GetFixAllProvider() => FixAllProvider.Create(
        static (context, document, diagnostics) => FixAsync(document, diagnostics, context.CancellationToken));

    /// <inheritdoc />
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        Document? updated = await FixAsync(context.Document, context.Diagnostics, context.CancellationToken).ConfigureAwait(false);
        if (updated is not null)
        {
            context.RegisterCodeFix(
                CodeAction.Create("左右を入れ替えて小さい値を左にする", _ => Task.FromResult(updated), "RAW451.ComparisonDirection"),
                context.Diagnostics);
        }
    }

    /// <summary>
    /// 複数の比較がある場合も、変更後にそれぞれの演算子と数値変換を照合します。
    /// </summary>
    private static async Task<Document?> FixAsync(
        Document document,
        ImmutableArray<Diagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        SemanticModel? model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (model is null)
        {
            return null;
        }

        SyntaxNode root = await model.SyntaxTree.GetRootAsync(cancellationToken).ConfigureAwait(false);
        CallerArgumentExpressionGuard caller = new(model, cancellationToken);
        SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<TextSpan, TextChange> changes = [];
        Dictionary<TextSpan, IBinaryOperation> originals = [];
        foreach (Diagnostic diagnostic in diagnostics)
        {
            SyntaxToken token = root.FindToken(diagnostic.Location.SourceSpan.Start);
            if (diagnostic.Location.SourceTree != root.SyntaxTree || token.Parent is not BinaryExpressionSyntax comparison
                || token.Kind() is not (SyntaxKind.GreaterThanToken or SyntaxKind.GreaterThanEqualsToken)
                || comparison.Ancestors().Any(static n => n is AnonymousFunctionExpressionSyntax or ArgumentSyntax)
                || model.GetOperation(comparison, cancellationToken) is not IBinaryOperation operation || !CanSwap(operation)
                || IsInExpressionTree(operation, model.Compilation))
            {
                continue;
            }

            TextSpan before = TextSpan.FromBounds(comparison.Left.Span.End, token.SpanStart);
            TextSpan after = TextSpan.FromBounds(token.Span.End, comparison.Right.SpanStart);
            if (caller.IsCaptured(root, token.Span) || !string.IsNullOrWhiteSpace(text.ToString(before))
                || !string.IsNullOrWhiteSpace(text.ToString(after)))
            {
                continue;
            }

            string op = token.IsKind(SyntaxKind.GreaterThanToken) ? "<" : "<=";
            string updated = comparison.Right.ToString() + text.ToString(before) + op + text.ToString(after) + comparison.Left.ToString();
            changes[comparison.Span] = new TextChange(comparison.Span, updated);
            originals[comparison.Span] = operation;
        }

        if (changes.Count == 0)
        {
            return null;
        }

        // 左右と演算子を入れ替えても式の文字数は変わりません。
        Document candidate = document.WithText(text.WithChanges(changes.Values));
        SemanticModel? rebound = await candidate.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (rebound is null)
        {
            return null;
        }

        SyntaxNode newRoot = await rebound.SyntaxTree.GetRootAsync(cancellationToken).ConfigureAwait(false);
        foreach (KeyValuePair<TextSpan, IBinaryOperation> item in originals)
        {
            IBinaryOperation original = item.Value;
            BinaryOperatorKind expected = original.OperatorKind == BinaryOperatorKind.GreaterThan
                ? BinaryOperatorKind.LessThan : BinaryOperatorKind.LessThanOrEqual;
            if (rebound.GetOperation(newRoot.FindNode(item.Key), cancellationToken) is not IBinaryOperation changed
                || changed.OperatorKind != expected || !CanSwap(changed)
                || !SameConversion(original.LeftOperand, changed.RightOperand)
                || !SameConversion(original.RightOperand, changed.LeftOperand))
            {
                return null;
            }
        }

        return await TernaryColumnAlignment.PreserveAsync(document, candidate, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// クエリ構文の where や select から暗黙に作られるラムダも、式ツリーに変換される場合は変更しません。
    /// </summary>
    private static bool IsInExpressionTree(IBinaryOperation comparison, Compilation compilation)
    {
        for (IOperation? parent = comparison.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is IConversionOperation { Type: INamedTypeSymbol { Name: "Expression", Arity: 1 } type }
                && SymbolEqualityComparer.Default.Equals(type.OriginalDefinition,
                    compilation.GetTypeByMetadataName("System.Linq.Expressions.Expression`1")))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Nullable、ユーザー定義の演算子、動的束縛と副作用を伴うオペランドを除きます。
    /// </summary>
    private static bool CanSwap(IBinaryOperation operation) =>
        operation.OperatorMethod is null && !operation.IsLifted
        && IsSimple(operation.LeftOperand) && IsSimple(operation.RightOperand);

    /// <summary>
    /// 数値定数、値渡し引数、参照ではないローカル変数と組み込みの暗黙変換だけを許可します。
    /// </summary>
    private static bool IsSimple(IOperation operand)
    {
        if (operand.Type?.SpecialType is not (SpecialType.System_SByte or SpecialType.System_Byte
            or SpecialType.System_Int16 or SpecialType.System_UInt16 or SpecialType.System_Int32 or SpecialType.System_UInt32
            or SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Single or SpecialType.System_Double
            or SpecialType.System_Decimal or SpecialType.System_Char))
        {
            return false;
        }

        return operand switch
        {
            IConversionOperation conversion => conversion.IsImplicit && !conversion.Conversion.IsUserDefined
                && conversion.OperatorMethod is null && IsSimple(conversion.Operand),
            IParameterReferenceOperation parameter => parameter.Parameter.RefKind == RefKind.None,
            ILocalReferenceOperation local => local.Local.RefKind == RefKind.None,
            ILiteralOperation or IFieldReferenceOperation or IUnaryOperation => operand.ConstantValue.HasValue,
            _ => false,
        };
    }

    /// <summary>
    /// 元の型と暗黙変換の各段階が入れ替え後も同じか確認します。
    /// </summary>
    private static bool SameConversion(IOperation before, IOperation after)
    {
        if (before.Kind != after.Kind || before.Type?.SpecialType != after.Type?.SpecialType)
        {
            return false;
        }

        return before is not IConversionOperation first
            || (after is IConversionOperation second && first.Conversion.IsNumeric == second.Conversion.IsNumeric
                && first.IsChecked == second.IsChecked && SameConversion(first.Operand, second.Operand));
    }
}
