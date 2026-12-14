using System.Composition;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.FindSymbols;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Rename;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;

/// <summary>
/// 通常のローカル変数と private フィールドの名前を宣言と参照先で変更します。
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(PrivateNameCodeFixProvider)), Shared]
public sealed class PrivateNameCodeFixProvider : CodeFixProvider
{
    /// <inheritdoc />
    public override ImmutableArray<string> FixableDiagnosticIds => ["RAW120A", "RAW120B", "RAW612"];

    /// <inheritdoc />
    public override FixAllProvider? GetFixAllProvider() => null;

    /// <inheritdoc />
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        Document document = context.Document;
        CancellationToken token = context.CancellationToken;
        SemanticModel? model = await document.GetSemanticModelAsync(token).ConfigureAwait(false);
        Diagnostic diagnostic = context.Diagnostics[0];
        if (model is null || diagnostic.Location.SourceTree != model.SyntaxTree)
        {
            return;
        }

        SyntaxNode root = await model.SyntaxTree.GetRootAsync(token).ConfigureAwait(false);
        SyntaxToken identifier = root.FindToken(diagnostic.Location.SourceSpan.Start);
        if (identifier.Parent is not VariableDeclaratorSyntax declaration || identifier.Span != diagnostic.Location.SourceSpan
            || identifier.Text != identifier.ValueText || model.GetDeclaredSymbol(declaration, token) is not { } symbol
            || GetNewName(model, symbol, declaration, diagnostic.Id, token) is not { } name
            || !SyntaxFacts.IsValidIdentifier(name) || SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None
            || SyntaxFacts.GetContextualKeywordKind(name) != SyntaxKind.None
            || !model.LookupSymbols(identifier.SpanStart, name: name).IsEmpty
            || !await CanRenameAsync(document, symbol, declaration, name, token).ConfigureAwait(false))
        {
            return;
        }

        Solution? solution = await RenameAsync(document, symbol, name, identifier.Span, token).ConfigureAwait(false);
        if (solution is not null)
        {
            context.RegisterCodeFix(CodeAction.Create(
                $"「{symbol.Name}」を「{name}」に変更する（参照先を確認）",
                _ => Task.FromResult(solution), diagnostic.Id + ".RenameSymbol"), diagnostic);
        }
    }

    /// <summary>
    /// 採用する規則と変換後の綴りを一意に決められる場合だけ名前を返します。
    /// </summary>
    private static string? GetNewName(SemanticModel model, ISymbol symbol, VariableDeclaratorSyntax declaration, string id, CancellationToken token)
    {
        if (id == "RAW612")
        {
            if (symbol is not ILocalSymbol { RefKind: RefKind.None } || declaration.Parent?.Parent is not LocalDeclarationStatementSyntax)
            {
                return null;
            }

            string[] words = symbol.Name.Split('_');
            if (words.Length < 2 || !words.All(IsWord))
            {
                return null;
            }

            return words[0] + string.Concat(words.Skip(1).Select(static word => char.ToUpperInvariant(word[0]) + word.Substring(1)));
        }

        if (symbol is not IFieldSymbol { DeclaredAccessibility: Accessibility.Private, IsConst: false, IsImplicitlyDeclared: false } field
            || !field.GetAttributes().IsEmpty || HasExternalContract(field.ContainingType)
            || Enabled("RAW120A") == Enabled("RAW120B") || !Enabled(id))
        {
            return null;
        }

        if (id == "RAW120A" && field.Name.StartsWith("_", StringComparison.Ordinal) && IsWord(field.Name.Substring(1)))
        {
            return field.Name.Substring(1);
        }

        return id == "RAW120B" && IsWord(field.Name) ? "_" + field.Name : null;

        static bool IsWord(string word) => word.Length != 0 && char.IsLower(word[0]) && word.All(char.IsLetterOrDigit);

        bool Enabled(string rule)
        {
            CompilationOptions options = model.Compilation.Options;
            if (!options.SpecificDiagnosticOptions.TryGetValue(rule, out ReportDiagnostic value) || value == ReportDiagnostic.Default)
            {
                SyntaxTreeOptionsProvider? provider = options.SyntaxTreeOptionsProvider;
                if (provider is null || (!provider.TryGetDiagnosticValue(model.SyntaxTree, rule, token, out value)
                    && !provider.TryGetGlobalDiagnosticValue(rule, token, out value)))
                {
                    return false;
                }
            }

            return value is not (ReportDiagnostic.Default or ReportDiagnostic.Suppress);
        }
    }

    /// <summary>
    /// 保存対象や、型からコードが生成される場合は、ソースに現れない参照もあるため見送ります。
    /// </summary>
    private static bool HasExternalContract(INamedTypeSymbol type)
    {
        for (INamedTypeSymbol? current = type; current is { SpecialType: SpecialType.None }; current = current.BaseType)
        {
            if (current.IsSerializable || !current.GetAttributes().IsEmpty
                || current.ContainingNamespace.ToDisplayString() is "UnityEngine" or "CommunityToolkit.Mvvm.ComponentModel"
                || current.Interfaces.Any(static i => i.ToDisplayString() == "System.Runtime.Serialization.ISerializable"))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 宣言の範囲で衝突する名前、生成コード、無効な分岐や文字列を介した参照の可能性を確認します。
    /// </summary>
    private static async Task<bool> CanRenameAsync(
        Document document,
        ISymbol symbol,
        VariableDeclaratorSyntax declaration,
        string name,
        CancellationToken token)
    {
        if (symbol is ILocalSymbol)
        {
            SyntaxNode? method = declaration.FirstAncestorOrSelf<BaseMethodDeclarationSyntax>();
            return method is not null && IsSafeScope(method);
        }

        foreach (SyntaxReference reference in symbol.ContainingType.DeclaringSyntaxReferences)
        {
            SyntaxNode part = await reference.GetSyntaxAsync(token).ConfigureAwait(false);
            Document? source = document.Project.GetDocument(part.SyntaxTree);
            if (source is null || !IsSafeScope(part))
            {
                return false;
            }
        }

        return true;

        bool IsSafeScope(SyntaxNode scope)
        {
            string path = scope.SyntaxTree.FilePath;
            if (path.EndsWith(".g.cs", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".g.i.cs", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".generated.cs", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".designer.cs", StringComparison.OrdinalIgnoreCase)
                || document.Project.CompilationOptions?.SyntaxTreeOptionsProvider?.IsGenerated(scope.SyntaxTree, token) == GeneratedKind.MarkedGenerated
                || scope.SyntaxTree.GetRoot(token).GetLeadingTrivia().ToString().IndexOf("<auto-generated", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            return !scope.DescendantTokens().Any(t => (t.IsKind(SyntaxKind.IdentifierToken) && t.ValueText == name)
                || (t.Parent is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression) && t.ValueText == symbol.Name))
                && !scope.DescendantTrivia().Any(t => t.IsKind(SyntaxKind.DisabledTextTrivia)
                    && t.ToString().IndexOf(symbol.Name, StringComparison.Ordinal) >= 0);
        }
    }

    /// <summary>
    /// Roslyn の名前変更結果を、シンボルから収集した宣言・参照と文書ごとに照合します。
    /// </summary>
    private static async Task<Solution?> RenameAsync(
        Document document, ISymbol symbol, string name, TextSpan declaration, CancellationToken token)
    {
        Solution original = document.Project.Solution;
        Dictionary<DocumentId, HashSet<TextSpan>> positions = new() { [document.Id] = [declaration] };
        var references = await SymbolFinder.FindReferencesAsync(symbol, original, token).ConfigureAwait(false);
        foreach (ReferenceLocation reference in references.SelectMany(static r => r.Locations))
        {
            if (reference.IsImplicit || reference.IsCandidateLocation || reference.Document.Project.Id != document.Project.Id
                || original.GetDocument(reference.Document.Id) is null)
            {
                return null;
            }

            if (!positions.TryGetValue(reference.Document.Id, out HashSet<TextSpan>? spans))
            {
                spans = [];
                positions.Add(reference.Document.Id, spans);
            }

            spans.Add(reference.Location.SourceSpan);
        }

        foreach (KeyValuePair<DocumentId, HashSet<TextSpan>> pair in positions)
        {
            Document source = original.GetDocument(pair.Key)!;
            SemanticModel? model = await source.GetSemanticModelAsync(token).ConfigureAwait(false);
            if (model is null || !source.GetLinkedDocumentIds().IsEmpty)
            {
                return null;
            }

            SyntaxNode root = await model.SyntaxTree.GetRootAsync(token).ConfigureAwait(false);
            if (pair.Value.Any(span => !CanChange(model, root, span, symbol.Name, token)))
            {
                return null;
            }
        }

        Solution updated = await Renamer.RenameSymbolAsync(original, symbol, new SymbolRenameOptions(), name, token).ConfigureAwait(false);
        var changes = updated.GetChanges(original).GetProjectChanges().SelectMany(static p => p.GetChangedDocuments());
        if (!positions.Keys.ToImmutableHashSet().SetEquals(changes))
        {
            return null;
        }

        foreach (KeyValuePair<DocumentId, HashSet<TextSpan>> pair in positions)
        {
            SourceText before = await original.GetDocument(pair.Key)!.GetTextAsync(token).ConfigureAwait(false);
            Document changed = updated.GetDocument(pair.Key)!;
            SourceText after = await changed.GetTextAsync(token).ConfigureAwait(false);
            SourceText expected = before.WithChanges(pair.Value.Select(span => new TextChange(span, name)));
            if (!after.ContentEquals(expected))
            {
                return null;
            }

            SemanticModel? model = await changed.GetSemanticModelAsync(token).ConfigureAwait(false);
            if (model is null || model.GetDiagnostics(cancellationToken: token).Any(static d => d.Severity == DiagnosticSeverity.Error))
            {
                return null;
            }
        }

        return updated;
    }

    /// <summary>
    /// nameof、匿名型、タプルなど、識別子の綴りが結果の一部になる参照を除きます。
    /// </summary>
    private static bool CanChange(SemanticModel model, SyntaxNode root, TextSpan span, string oldName, CancellationToken cancellationToken)
    {
        SyntaxToken token = root.FindToken(span.Start);
        if (token.Text != oldName || token.Span != span || token.Parent is null)
        {
            return false;
        }

        foreach (SyntaxNode ancestor in token.Parent.AncestorsAndSelf())
        {
            // 呼び出し元の式を文字列として受け取る API では識別子も実行時の値になります。
            if (ancestor is ArgumentSyntax argument
                && model.GetOperation(argument, cancellationToken) is IArgumentOperation { Parameter.ContainingSymbol: IMethodSymbol method }
                && method.Parameters.Any(static p => p.GetAttributes().Any(static attr =>
                    attr.AttributeClass?.ToDisplayString() == "System.Runtime.CompilerServices.CallerArgumentExpressionAttribute")))
            {
                return false;
            }

            if (ancestor is InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "nameof" } }
                or AnonymousObjectMemberDeclaratorSyntax { NameEquals: null }
                or ArgumentSyntax { Parent: TupleExpressionSyntax, NameColon: null }
                or AnonymousFunctionExpressionSyntax)
            {
                return false;
            }
        }

        return true;
    }
}
