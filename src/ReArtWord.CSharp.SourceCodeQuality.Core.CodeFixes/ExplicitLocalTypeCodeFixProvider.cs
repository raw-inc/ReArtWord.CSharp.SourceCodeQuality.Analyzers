using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;

/// <summary>
/// 暗黙に型指定されたローカル変数を、同じ型と束縛を保つ明示型に変更します。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(ExplicitLocalTypeCodeFixProvider)), Shared]
public sealed class ExplicitLocalTypeCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW420", "RAW421"];

    /// <inheritdoc />
    public override FixAllProvider? GetFixAllProvider() => null;

    /// <inheritdoc />
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        Document? updated = await FixAsync(context.Document, context.Diagnostics, context.CancellationToken).ConfigureAwait(false);
        if (updated is not null)
        {
            context.RegisterCodeFix(
                CodeAction.Create("推論された型を明示する", _ => Task.FromResult(updated), "RAW420.ExplicitLocalType"),
                context.Diagnostics);
        }
    }

    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions
            | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>
    /// 同じ var に複数の診断がある場合も、宣言シンボルに対して1つの操作を作ります。
    /// </summary>
    private static async Task<Document?> FixAsync(Document document, ImmutableArray<Diagnostic> diagnostics, CancellationToken cancellationToken)
    {
        SemanticModel? model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        Diagnostic diagnostic = diagnostics[0];
        if (model is null || diagnostic.Location.SourceTree != model.SyntaxTree)
        {
            return null;
        }

        SyntaxNode root = await model.SyntaxTree.GetRootAsync(cancellationToken).ConfigureAwait(false);
        CallerArgumentExpressionGuard caller = new(model, cancellationToken);
        TextSpan span = diagnostic.Location.SourceSpan;
        if (caller.IsCaptured(root, span) || root.FindNode(span) is not IdentifierNameSyntax { IsVar: true } name
            || model.GetAliasInfo(name, cancellationToken) is not null
            || Local(model, name, cancellationToken) is not { } local
            || !IsNameable(local.Type) || local.Type.Name == "var")
        {
            return null;
        }

        string explicitType = local.Type.ToMinimalDisplayString(model, span.Start, TypeFormat);
        if (explicitType == name.ToString() || SyntaxFactory.ParseTypeName(explicitType).ContainsDiagnostics)
        {
            return null;
        }

        SourceText text = await document.GetTextAsync(cancellationToken).ConfigureAwait(false);
        Document updated = document.WithText(text.WithChanges(new TextChange(span, explicitType)));
        SemanticModel? after = await updated.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (after is null)
        {
            return null;
        }

        SyntaxNode newRoot = await after.SyntaxTree.GetRootAsync(cancellationToken).ConfigureAwait(false);
        if (newRoot.FindNode(new TextSpan(span.Start, explicitType.Length)) is not TypeSyntax replacement
            || Local(after, replacement, cancellationToken) is not { } declared
            || local.RefKind != declared.RefKind || !SameType(local.Type, declared.Type)
            || !SameBinding(model, name, after, replacement, cancellationToken))
        {
            return null;
        }

        var diagnosticsAfter = after.GetDiagnostics(cancellationToken: cancellationToken);
        if (diagnosticsAfter.Any(static d => d.Severity == DiagnosticSeverity.Error)
            || !Warnings(model.GetDiagnostics(cancellationToken: cancellationToken)).SequenceEqual(Warnings(diagnosticsAfter)))
        {
            return null;
        }

        return await TernaryColumnAlignment.PreserveAsync(document, updated, cancellationToken).ConfigureAwait(false);

        static IEnumerable<string> Warnings(ImmutableArray<Diagnostic> items) =>
            items.Where(static d => d.Severity == DiagnosticSeverity.Warning).Select(static d => d.Id);
    }

    /// <summary>
    /// ローカル宣言、using、for、foreach、out 引数から宣言シンボルを取得します。
    /// </summary>
    private static ILocalSymbol? Local(SemanticModel model, TypeSyntax type, CancellationToken cancellationToken) =>
        type.Parent switch
        {
            VariableDeclarationSyntax { Variables.Count: 1 } declaration
                => model.GetDeclaredSymbol(declaration.Variables[0], cancellationToken) as ILocalSymbol,
            ForEachStatementSyntax loop => model.GetDeclaredSymbol(loop, cancellationToken) as ILocalSymbol,
            DeclarationExpressionSyntax { Designation: SingleVariableDesignationSyntax variable }
                => model.GetDeclaredSymbol(variable, cancellationToken) as ILocalSymbol,
            _ => null,
        };

    /// <summary>
    /// 配列や型引数の内側にも匿名型・エラー型を含まないことを確認します。
    /// </summary>
    private static bool IsNameable(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => IsNameable(array.ElementType),
        INamedTypeSymbol named => !named.IsAnonymousType && named.TypeKind != TypeKind.Error
            && named.TypeArguments.All(IsNameable) && (named.ContainingType is null || IsNameable(named.ContainingType)),
        _ => type.TypeKind == TypeKind.TypeParameter,
    };

    /// <summary>
    /// 別のコンパイルに属するため、型引数、タプルの要素名と nullable 注釈を含む完全名で比較します。
    /// </summary>
    private static bool SameType(ITypeSymbol? left, ITypeSymbol? right) =>
        left?.ToDisplayString(TypeFormat) == right?.ToDisplayString(TypeFormat)
        && Equals(left?.ContainingAssembly?.Identity, right?.ContainingAssembly?.Identity);

    /// <summary>
    /// 型の明示が影響する式の変換と、選択されたメソッドを確認します。
    /// </summary>
    private static bool SameBinding(SemanticModel before, TypeSyntax original, SemanticModel after, TypeSyntax replacement, CancellationToken token)
    {
        switch (original.Parent, replacement.Parent)
        {
            case (ForEachStatementSyntax oldLoop, ForEachStatementSyntax newLoop):
                ForEachStatementInfo x = before.GetForEachStatementInfo(oldLoop);
                ForEachStatementInfo y = after.GetForEachStatementInfo(newLoop);
                return SameType(x.ElementType, y.ElementType)
                    && x.ElementConversion.IsIdentity && y.ElementConversion.IsIdentity
                    && x.CurrentConversion.IsIdentity == y.CurrentConversion.IsIdentity
                    && SameMember(x.GetEnumeratorMethod, y.GetEnumeratorMethod)
                    && SameMember(x.CurrentProperty, y.CurrentProperty)
                    && SameMember(x.MoveNextMethod, y.MoveNextMethod);
            case (DeclarationExpressionSyntax oldOut, DeclarationExpressionSyntax newOut):
                if (oldOut.Parent?.Parent?.Parent is not InvocationExpressionSyntax oldCall
                    || newOut.Parent?.Parent?.Parent is not InvocationExpressionSyntax newCall)
                {
                    return false;
                }

                return before.GetSymbolInfo(oldCall, token).Symbol is IMethodSymbol method
                    && SameMember(method, after.GetSymbolInfo(newCall, token).Symbol);
            case (VariableDeclarationSyntax a, VariableDeclarationSyntax b):
                if (a.Variables[0].Initializer?.Value is not { } oldValue || b.Variables[0].Initializer?.Value is not { } newValue)
                {
                    return false;
                }

                return SameType(before.GetTypeInfo(oldValue, token).Type, after.GetTypeInfo(newValue, token).Type)
                    && after.GetConversion(newValue, token).IsIdentity
                    && SameMember(before.GetSymbolInfo(oldValue, token).Symbol, after.GetSymbolInfo(newValue, token).Symbol);
            default:
                return false;
        }

        static bool SameMember(ISymbol? left, ISymbol? right) =>
            left?.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat) == right?.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat)
            && Equals(left?.ContainingAssembly?.Identity, right?.ContainingAssembly?.Identity);
    }
}
