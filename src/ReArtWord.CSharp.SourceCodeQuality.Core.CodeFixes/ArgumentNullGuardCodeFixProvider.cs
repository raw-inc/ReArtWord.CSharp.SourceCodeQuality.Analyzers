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
/// 単独の null ガードを、引数名を明示した ThrowIfNull に変更します。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ArgumentNullGuardCodeFixProvider)), Shared]
public sealed class ArgumentNullGuardCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW340"];

    /// <inheritdoc />
    public override FixAllProvider? GetFixAllProvider() => null;

    /// <inheritdoc />
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        Document? updated = await FixAsync(context.Document, context.Diagnostics, context.CancellationToken).ConfigureAwait(false);
        if (updated is not null)
        {
            context.RegisterCodeFix(
                CodeAction.Create("ThrowIfNull に変更する（スタックトレースの違いを確認）", _ => Task.FromResult(updated), "RAW340.ArgumentNullGuard"),
                context.Diagnostics);
        }
    }

    /// <summary>
    /// 例外の生成箇所から if 文に戻り、検査対象と例外に渡す引数名が同じであることを確かめます。
    /// </summary>
    private static async Task<Document?> FixAsync(Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
    {
        SemanticModel? model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (model is null || model.SyntaxTree != diagnostics[0].Location.SourceTree)
        {
            return null;
        }

        SyntaxNode root = await model.SyntaxTree.GetRootAsync(cancellationToken).ConfigureAwait(false);
        CallerArgumentExpressionGuard caller = new(model, cancellationToken);
        SyntaxToken token = root.FindToken(diagnostics[0].Location.SourceSpan.Start);
        if (caller.IsCaptured(root, token.Span)
            || token.Parent?.FirstAncestorOrSelf<ObjectCreationExpressionSyntax>() is not
                { Parent: ThrowStatementSyntax statement, Initializer: null, ArgumentList.Arguments.Count: 1 } creation
            || model.GetOperation(creation, cancellationToken) is not IObjectCreationOperation
                { Constructor: { Parameters.Length: 1 } constructor } operation
            || constructor.Parameters[0].Type.SpecialType != SpecialType.System_String
            || !IsStandardException(model, constructor.ContainingType)
            || operation.Arguments[0].Value is not INameOfOperation { Argument: IParameterReferenceOperation named })
        {
            return null;
        }

        StatementSyntax body = statement.Parent is BlockSyntax { Statements.Count: 1 } block ? block : statement;
        if (body.Parent is not IfStatementSyntax { Else: null, Parent: BlockSyntax } guard
            || guard.Statement != body || guard.ContainsDiagnostics || guard.ContainsDirectives
            || guard.DescendantTrivia(guard.Span).Any(static trivia =>
                !trivia.IsKind(SyntaxKind.WhitespaceTrivia) && !trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            || GetCheckedParameter(model, guard.Condition, cancellationToken) is not { } identifier
            || model.GetSymbolInfo(identifier, cancellationToken).Symbol is not IParameterSymbol
                { RefKind: RefKind.None, Type.IsReferenceType: true } parameter
            || parameter.Type.TypeKind == TypeKind.Dynamic || !SymbolEqualityComparer.Default.Equals(named.Parameter, parameter))
        {
            return null;
        }

        string call = $"{creation.Type}.ThrowIfNull({identifier}, nameof({identifier}));";
        SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        Document updated = document.WithText(text.WithChanges(new TextChange(guard.Span, call)));
        SemanticModel? after = await updated.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (after is null)
        {
            return null;
        }

        SyntaxNode changed = await after.SyntaxTree.GetRootAsync(cancellationToken).ConfigureAwait(false);
        SyntaxNode replacement = changed.FindNode(new TextSpan(guard.SpanStart, call.Length));
        if (replacement is not ExpressionStatementSyntax { Expression: InvocationExpressionSyntax invocation }
            || after.GetOperation(invocation, cancellationToken) is not IInvocationOperation
                { TargetMethod: { IsStatic: true, Name: "ThrowIfNull", Parameters.Length: 2 } target, Arguments.Length: 2 } result
            || !IsStandardException(after, target.ContainingType)
            || target.Parameters[0].Type.SpecialType != SpecialType.System_Object
            || target.Parameters[1].Type.SpecialType != SpecialType.System_String
            || result.Arguments[1].Value.ConstantValue is not { HasValue: true, Value: string name } || name != parameter.Name
            || after.GetSymbolInfo(invocation.ArgumentList.Arguments[0].Expression, cancellationToken).Symbol is not IParameterSymbol bound
            || bound.Ordinal != parameter.Ordinal || bound.Name != parameter.Name
            || after.GetDiagnostics(replacement.Span, cancellationToken).Any(static d => d.Severity >= DiagnosticSeverity.Warning))
        {
            return null;
        }

        return await TernaryColumnAlignment.PreserveAsync(document, updated, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// is null、または独自の演算子や変換を使わない == null に限定します。
    /// </summary>
    private static IdentifierNameSyntax? GetCheckedParameter(SemanticModel model, ExpressionSyntax condition, CancellationToken token)
    {
        if (condition is IsPatternExpressionSyntax { Pattern: ConstantPatternSyntax pattern, Expression: IdentifierNameSyntax name }
            && pattern.Expression.IsKind(SyntaxKind.NullLiteralExpression))
        {
            return name;
        }

        if (condition is BinaryExpressionSyntax comparison && comparison.IsKind(SyntaxKind.EqualsExpression)
            && model.GetOperation(comparison, token) is IBinaryOperation { OperatorMethod: null, IsLifted: false })
        {
            ExpressionSyntax? value = comparison.Left.IsKind(SyntaxKind.NullLiteralExpression) ? comparison.Right
                : comparison.Right.IsKind(SyntaxKind.NullLiteralExpression) ? comparison.Left : null;
            if (value is IdentifierNameSyntax identifier && !model.GetConversion(identifier, token).IsUserDefined)
            {
                return identifier;
            }
        }

        return null;
    }

    /// <summary>
    /// 利用先で定義された同名の型は扱いません。
    /// </summary>
    private static bool IsStandardException(SemanticModel model, INamedTypeSymbol type) =>
        SymbolEqualityComparer.Default.Equals(type, model.Compilation.GetTypeByMetadataName("System.ArgumentNullException"))
        && SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, model.Compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly);
}
