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
/// 組み込みの参照型の null 比較を言語版に応じたパターンへ変更します。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(NullPatternCodeFixProvider)), Shared]
public sealed class NullPatternCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW460"];

    /// <inheritdoc />
    public override FixAllProvider? GetFixAllProvider() => null;

    /// <inheritdoc />
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        Document? updated = await FixAsync(context.Document, context.Diagnostics, context.CancellationToken).ConfigureAwait(false);
        if (updated is not null)
        {
            context.RegisterCodeFix(
                CodeAction.Create("null 判定にパターンを使う", _ => Task.FromResult(updated), "RAW460.NullPattern"),
                context.Diagnostics);
        }
    }

    /// <summary>
    /// 演算子と変換を調べ、パターンに変更しても評価対象を1回だけ評価することを確認します。
    /// </summary>
    private static async Task<Document?> FixAsync(Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
    {
        SemanticModel? model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (model?.SyntaxTree.Options is not CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp7 } options
            || diagnostics[0].Location.SourceTree != model.SyntaxTree)
        {
            return null;
        }

        SyntaxNode root = await model.SyntaxTree.GetRootAsync(cancellationToken).ConfigureAwait(false);
        CallerArgumentExpressionGuard caller = new(model, cancellationToken);
        SyntaxToken token = root.FindToken(diagnostics[0].Location.SourceSpan.Start);
        if (caller.IsCaptured(root, token.Span) || token.Parent is not BinaryExpressionSyntax comparison || comparison.ContainsDiagnostics
            || comparison.Ancestors().Any(static n => n is AnonymousFunctionExpressionSyntax or ArgumentSyntax)
            || model.GetOperation(comparison, cancellationToken) is not IBinaryOperation
                { OperatorMethod: null, IsLifted: false, OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals } operation)
        {
            return null;
        }

        bool nullOnLeft = comparison.Left.IsKind(SyntaxKind.NullLiteralExpression);
        ExpressionSyntax operand = nullOnLeft ? comparison.Right : comparison.Left;
        ITypeSymbol? type = model.GetTypeInfo(operand, cancellationToken).Type;
        if (type is not { IsReferenceType: true } || type.TypeKind == TypeKind.Dynamic
            || !IsBuiltIn(operation.LeftOperand) || !IsBuiltIn(operation.RightOperand)
            || model.GetConversion(operand, cancellationToken).IsUserDefined
            || comparison.DescendantTrivia(comparison.Span).Any(static t =>
                !t.IsKind(SyntaxKind.WhitespaceTrivia) && !t.IsKind(SyntaxKind.EndOfLineTrivia)))
        {
            return null;
        }

        string value = operand is BinaryExpressionSyntax or ConditionalExpressionSyntax
            ? "(" + operand + ")" : operand.ToString();
        string pattern = operation.OperatorKind switch
        {
            BinaryOperatorKind.Equals => value + " is null",
            _ when options.LanguageVersion >= LanguageVersion.CSharp9 => value + " is not null",
            _ => "!(" + value + " is null)",
        };

        SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        Document updated = document.WithText(text.WithChanges(new TextChange(comparison.Span, pattern)));
        SemanticModel? rebound = await updated.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (rebound is null || rebound.GetDiagnostics(cancellationToken: cancellationToken).Any(static d => d.Severity == DiagnosticSeverity.Error))
        {
            return null;
        }

        SyntaxNode changed = await rebound.SyntaxTree.GetRootAsync(cancellationToken).ConfigureAwait(false);
        SyntaxNode replacement = changed.FindNode(new TextSpan(comparison.SpanStart, pattern.Length));
        if (replacement.SpanStart != comparison.SpanStart || replacement.Span.Length != pattern.Length
            || replacement.DescendantNodesAndSelf().OfType<IsPatternExpressionSyntax>().FirstOrDefault() is not { } test
            || !SyntaxFactory.AreEquivalent(operand, test.Expression is ParenthesizedExpressionSyntax group
                && operand is not ParenthesizedExpressionSyntax ? group.Expression : test.Expression))
        {
            return null;
        }

        return await TernaryColumnAlignment.PreserveAsync(document, updated, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// 独自の暗黙変換を含む比較では変換自体に処理があるため、書き換えません。
    /// </summary>
    private static bool IsBuiltIn(IOperation value)
    {
        while (value is IConversionOperation conversion)
        {
            if (conversion.OperatorMethod is not null || conversion.Conversion.IsUserDefined)
            {
                return false;
            }

            value = conversion.Operand;
        }

        return value.Type?.TypeKind != TypeKind.Dynamic;
    }
}
