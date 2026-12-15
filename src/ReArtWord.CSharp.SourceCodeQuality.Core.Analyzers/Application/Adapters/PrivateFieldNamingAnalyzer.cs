using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// privateフィールド命名規約を検証するAnalyzerです。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PrivateFieldNamingAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(
            DiagnosticCatalog.PrivateFieldNamingWithUnderscoreRule,
            DiagnosticCatalog.PrivateFieldNamingWithoutUnderscoreRule,
            DiagnosticCatalog.PrivateFieldNamingConflictRule);

    /// <summary>
    /// Analyzer初期化処理です。
    /// </summary>
    /// <param name="context">解析コンテキストです。</param>
    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeFile, SyntaxKind.CompilationUnit);
    }

    /// <summary>
    /// ファイルの設定を一度だけ確認し、対象フィールドを宣言順に検査します。
    /// </summary>
    private static void AnalyzeFile(SyntaxNodeAnalysisContext context)
    {
        SyntaxTree tree = context.Node.SyntaxTree;
        if (!ProductionCodeFilter.IsProductionCode(tree, context.Compilation))
        {
            return;
        }

        DiagnosticDescriptor withPrefix = DiagnosticCatalog.PrivateFieldNamingWithUnderscoreRule;
        DiagnosticDescriptor withoutPrefix = DiagnosticCatalog.PrivateFieldNamingWithoutUnderscoreRule;
        bool withUnderscore = PrivateFieldNamingPolicy.IsEnabled(withPrefix, tree, context.Compilation, context.CancellationToken);
        bool withoutUnderscore = PrivateFieldNamingPolicy.IsEnabled(withoutPrefix, tree, context.Compilation, context.CancellationToken);
        if (!withUnderscore && !withoutUnderscore)
        {
            return;
        }

        bool conflict = withUnderscore && withoutUnderscore;
        INamedTypeSymbol? generatedCode = conflict
            ? context.Compilation.GetTypeByMetadataName("System.CodeDom.Compiler.GeneratedCodeAttribute")
            : null;
        IEnumerable<SyntaxNode> declarations = context.Node.DescendantNodes(
            static node => node is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax or TypeDeclarationSyntax);
        foreach (FieldDeclarationSyntax declaration in declarations.OfType<FieldDeclarationSyntax>())
        {
            if (generatedCode is not null && IsGeneratedDeclaration(context, declaration, generatedCode))
            {
                continue;
            }

            foreach (VariableDeclaratorSyntax variable in declaration.Declaration.Variables)
            {
                if (context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken) is not IFieldSymbol field
                    || !PrivateFieldNamingPolicy.IsTarget(field))
                {
                    continue;
                }

                if (conflict)
                {
                    Diagnostic diagnostic = Diagnostic.Create(DiagnosticCatalog.PrivateFieldNamingConflictRule, variable.Identifier.GetLocation());
                    if (!CompilationWithAnalyzers.GetEffectiveDiagnostics(ImmutableArray.Create(diagnostic), context.Compilation)
                        .Any(static item => !item.IsSuppressed))
                    {
                        continue;
                    }

                    context.ReportDiagnostic(diagnostic);
                    return;
                }

                bool valid = withUnderscore
                    ? IsLowerCamelCaseWithLeadingUnderscore(field.Name)
                    : IsLowerCamelCaseWithoutLeadingUnderscore(field.Name);
                if (!valid)
                {
                    DiagnosticDescriptor rule = withUnderscore ? withPrefix : withoutPrefix;
                    context.ReportDiagnostic(Diagnostic.Create(rule, variable.Identifier.GetLocation(), field.Name));
                }
            }
        }
    }

    /// <summary>
    /// 部分型の別の宣言に付いた属性を混同しないよう、フィールドとそれを囲む宣言の属性だけを調べます。
    /// </summary>
    private static bool IsGeneratedDeclaration(
        SyntaxNodeAnalysisContext context, FieldDeclarationSyntax field, INamedTypeSymbol generatedCode)
    {
        for (MemberDeclarationSyntax? declaration = field; declaration is not null; declaration = declaration.Parent as TypeDeclarationSyntax)
        {
            foreach (AttributeListSyntax list in declaration.AttributeLists)
            {
                foreach (AttributeSyntax attribute in list.Attributes)
                {
                    var type = context.SemanticModel.GetTypeInfo(attribute, context.CancellationToken).Type;
                    if (SymbolEqualityComparer.Default.Equals(type, generatedCode))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>
    /// 先頭アンダースコア付きlowerCamelCaseか判定します。
    /// </summary>
    /// <param name="name">判定対象名です。</param>
    /// <returns>形式に一致する場合は <see langword="true" /> を返します。</returns>
    private static bool IsLowerCamelCaseWithLeadingUnderscore(string name)
    {
        if (name.Length < 2 || name[0] != '_' || !char.IsLower(name[1]))
        {
            return false;
        }

        for (int index = 2; index < name.Length; index++)
        {
            if (!char.IsLetterOrDigit(name[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// アンダースコア無しlowerCamelCaseか判定します。
    /// </summary>
    /// <param name="name">判定対象名です。</param>
    /// <returns>形式に一致する場合は <see langword="true" /> を返します。</returns>
    private static bool IsLowerCamelCaseWithoutLeadingUnderscore(string name)
    {
        if (name.Length == 0 || name[0] == '_' || !char.IsLower(name[0]))
        {
            return false;
        }

        for (int index = 1; index < name.Length; index++)
        {
            if (!char.IsLetterOrDigit(name[index]))
            {
                return false;
            }
        }

        return true;
    }
}
