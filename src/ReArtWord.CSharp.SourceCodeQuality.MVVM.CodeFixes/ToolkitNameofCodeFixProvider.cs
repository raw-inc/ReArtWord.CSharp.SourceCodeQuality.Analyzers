using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ReArtWord.CSharp.SourceCodeQuality.MVVM.CodeFixes;

/// <summary>
/// Toolkitの属性引数について、文字列の値と参照先が一致する nameof を提示します。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ToolkitNameofCodeFixProvider)), Shared]
public sealed class ToolkitNameofCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAWMVVM006", "RAWMVVM007"];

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
                CodeAction.Create("メンバー名を nameof に変更する", _ => Task.FromResult(updated), "RAWMVVM006.ToolkitNameof"),
                context.Diagnostics);
        }
    }

    /// <summary>
    /// 個々の引数を照合し、同じ属性の複数の引数もまとめて再検証します。
    /// </summary>
    private static async Task<Document?> FixAsync(Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
    {
        SemanticModel? model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (model?.SyntaxTree.Options is not CSharpParseOptions { LanguageVersion: >= LanguageVersion.CSharp6 })
        {
            return null;
        }

        SyntaxNode root = await model.SyntaxTree.GetRootAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<LiteralExpressionSyntax, ISymbol> targets = [];
        foreach (Diagnostic diagnostic in diagnostics)
        {
            if (diagnostic.Location.SourceTree == root.SyntaxTree
                && root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true) is LiteralExpressionSyntax literal
                && FindTarget(model, literal, diagnostic.Id, cancellationToken) is { } member)
            {
                targets[literal] = member;
            }
        }

        if (targets.Count == 0)
        {
            return null;
        }

        SyntaxAnnotation marker = new();
        SyntaxNode changed = root.ReplaceNodes(targets.Keys, (literal, _) =>
        {
            string name = targets[literal].Name;
            string identifier = SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;
            return SyntaxFactory.ParseExpression("nameof(" + identifier + ")").WithTriviaFrom(literal).WithAdditionalAnnotations(marker);
        });

        Document updated = document.WithSyntaxRoot(changed);
        SemanticModel? after = await updated.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (after is null)
        {
            return null;
        }

        SyntaxNode result = await after.SyntaxTree.GetRootAsync(cancellationToken).ConfigureAwait(false);
        var expressions = result.GetAnnotatedNodes(marker).OfType<InvocationExpressionSyntax>().ToArray();
        if (expressions.Length != targets.Count)
        {
            return null;
        }

        int index = 0;
        foreach (ISymbol target in targets.OrderBy(static pair => pair.Key.SpanStart).Select(static pair => pair.Value))
        {
            InvocationExpressionSyntax expression = expressions[index++];
            ExpressionSyntax argument = expression.ArgumentList.Arguments[0].Expression;
            SymbolInfo info = after.GetSymbolInfo(argument, cancellationToken);
            ISymbol? actual = info.Symbol ?? (info.CandidateReason == CandidateReason.MemberGroup && info.CandidateSymbols.Length == 1
                ? info.CandidateSymbols[0] : null);
            if (actual is null || target.GetDocumentationCommentId() is not { } id || actual.GetDocumentationCommentId() != id
                || !Equals(target.ContainingAssembly.Identity, actual.ContainingAssembly.Identity)
                || after.GetConstantValue(expression, cancellationToken) is not { HasValue: true, Value: string value } || value != target.Name
                || after.GetDiagnostics(expression.Span, cancellationToken).Any(static d => d.Severity >= DiagnosticSeverity.Warning))
            {
                return null;
            }
        }

        return updated;
    }

    /// <summary>
    /// 属性の型、引数の用途、参照できるメンバーを確認します。連結式などの一部分は対象外です。
    /// </summary>
    private static ISymbol? FindTarget(SemanticModel model, LiteralExpressionSyntax literal, string id, CancellationToken cancellationToken)
    {
        if (!literal.IsKind(SyntaxKind.StringLiteralExpression)
            || literal.Parent is not AttributeArgumentSyntax { Parent.Parent: AttributeSyntax attribute } argument
            || model.GetSymbolInfo(attribute, cancellationToken).Symbol is not IMethodSymbol constructor
            || constructor.ContainingAssembly.Name != "CommunityToolkit.Mvvm" || !constructor.Locations.All(static l => l.IsInMetadata)
            || attribute.FirstAncestorOrSelf<TypeDeclarationSyntax>() is not { } declaration
            || model.GetDeclaredSymbol(declaration, cancellationToken) is not { } owner)
        {
            return null;
        }

        bool command = id == "RAWMVVM006";
        string attributeType = command ? "CommunityToolkit.Mvvm.Input.RelayCommandAttribute"
            : "CommunityToolkit.Mvvm.ComponentModel.NotifyPropertyChangedForAttribute";
        if (!SymbolEqualityComparer.Default.Equals(constructor.ContainingType, model.Compilation.GetTypeByMetadataName(attributeType))
            || (command ? argument.NameEquals?.Name.Identifier.ValueText != "CanExecute" : argument.NameEquals is not null))
        {
            return null;
        }

        string name = literal.Token.ValueText;
        if (name.Length == 0)
        {
            return null;
        }

        ImmutableArray<ISymbol> symbols = model.LookupSymbols(literal.SpanStart, owner, name, includeReducedExtensionMethods: false);
        if (symbols.Length != 1 || !model.IsAccessible(literal.SpanStart, symbols[0]))
        {
            return null;
        }

        if (symbols[0] is IPropertySymbol { IsIndexer: false, GetMethod: { } getter } property
            && model.IsAccessible(literal.SpanStart, getter) && (!command || property.Type.SpecialType == SpecialType.System_Boolean))
        {
            return property;
        }

        if (!command || symbols[0] is not IMethodSymbol { MethodKind: MethodKind.Ordinary, Arity: 0 } method
            || method.ReturnType.SpecialType != SpecialType.System_Boolean)
        {
            return null;
        }

        if (method.Parameters.Length == 0)
        {
            return method;
        }

        return method.Parameters.Length == 1 && method.Parameters[0] is { RefKind: RefKind.None } parameter
            && attribute.Parent?.Parent is MethodDeclarationSyntax declarationMethod
            && model.GetDeclaredSymbol(declarationMethod, cancellationToken) is { Parameters.Length: 1 } commandMethod
            && SymbolEqualityComparer.Default.Equals(commandMethod.Parameters[0].Type, parameter.Type) ? method : null;
    }
}
