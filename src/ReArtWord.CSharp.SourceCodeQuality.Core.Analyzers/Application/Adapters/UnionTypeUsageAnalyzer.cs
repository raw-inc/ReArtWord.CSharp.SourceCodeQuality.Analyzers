using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// Union型の宣言と型名を指定した箇所を検査します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnionTypeUsageAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticCatalog.UnionTypeUsageRule);

    /// <summary>
    /// Union型を扱えるコンパイルで宣言と参照の検査を登録します。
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
        context.RegisterCompilationStartAction(static start =>
        {
            INamedTypeSymbol? attribute = start.Compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.UnionAttribute");
            if (attribute is null)
            {
                return;
            }

            UnionTypeInspector inspector = new(start.Compilation, attribute);
            start.RegisterSymbolAction(symbol => AnalyzeDeclaration(symbol, inspector), SymbolKind.NamedType);
            start.RegisterSyntaxNodeAction(
                node => AnalyzeTypeName(node, inspector),
                SyntaxKind.IdentifierName,
                SyntaxKind.GenericName);
        });
    }

    /// <summary>
    /// 宣言の型名に報告します。
    /// </summary>
    /// <param name="context">シンボルの解析コンテキストです。</param>
    /// <param name="inspector">Union型の判定に使う型情報です。</param>
    private static void AnalyzeDeclaration(SymbolAnalysisContext context, UnionTypeInspector inspector)
    {
        if (context.Symbol is not INamedTypeSymbol type || type.IsImplicitlyDeclared || !inspector.IsUnion(type))
        {
            return;
        }

        foreach (Location location in type.Locations)
        {
            if (location.SourceTree is { } tree && ProductionCodeFilter.IsProductionCode(tree, context.Compilation))
            {
                context.ReportDiagnostic(CreateDiagnostic(type, location, inspector));
            }
        }
    }

    /// <summary>
    /// 別名を含めて型名を解決し、変数名やメソッド名と区別します。
    /// </summary>
    /// <param name="context">構文ノードの解析コンテキストです。</param>
    /// <param name="inspector">Union型の判定に使う型情報です。</param>
    private static void AnalyzeTypeName(SyntaxNodeAnalysisContext context, UnionTypeInspector inspector)
    {
        if (context.Node is not SimpleNameSyntax name || name.IsVar
            || context.SemanticModel.GetSymbolInfo(name, context.CancellationToken).Symbol is not INamedTypeSymbol type
            || !inspector.IsUnion(type)
            || !ProductionCodeFilter.IsProductionCode(name.SyntaxTree, context.Compilation))
        {
            return;
        }

        context.ReportDiagnostic(CreateDiagnostic(type, name.Identifier.GetLocation(), inspector));
    }

    /// <summary>
    /// 格納方法に応じた案内を付けて診断を作成します。
    /// </summary>
    /// <param name="type">Union型です。</param>
    /// <param name="location">型名の位置です。</param>
    /// <param name="inspector">Union型の判定に使う型情報です。</param>
    /// <returns>報告する診断です。</returns>
    private static Diagnostic CreateDiagnostic(INamedTypeSymbol type, Location location, UnionTypeInspector inspector)
    {
        string guidance = inspector.BoxesValueType(type)
            ? DiagnosticCatalog.UnionBoxingGuidance
            : DiagnosticCatalog.UnionDesignGuidance;
        return Diagnostic.Create(DiagnosticCatalog.UnionTypeUsageRule, location, type.Name, guidance);
    }
}
