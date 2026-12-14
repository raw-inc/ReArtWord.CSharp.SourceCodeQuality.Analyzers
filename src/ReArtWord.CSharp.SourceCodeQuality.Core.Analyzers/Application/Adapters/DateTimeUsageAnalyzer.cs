using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Configuration;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// DateTime型利用を検証するAnalyzerです。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DateTimeUsageAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticCatalog.DateTimeUsageRecommendationRule);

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
        context.RegisterCompilationStartAction(static compilationContext =>
        {
            if (!TargetFrameworkVersionDetector.IsNet8OrGreater(compilationContext.Compilation))
            {
                return;
            }

            compilationContext.RegisterSyntaxNodeAction(AnalyzeIdentifierName, SyntaxKind.IdentifierName);
        });
    }

    /// <summary>
    /// 識別子名を解析します。
    /// </summary>
    /// <param name="context">構文ノード解析コンテキストです。</param>
    private static void AnalyzeIdentifierName(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not IdentifierNameSyntax identifierName)
        {
            return;
        }

        if (!ProductionCodeFilter.IsProductionCode(identifierName.SyntaxTree, context.SemanticModel.Compilation))
        {
            return;
        }

        if (!IsDateTimeReference(context, identifierName))
        {
            return;
        }

        context.ReportDiagnostic(
            Diagnostic.Create(
                DiagnosticCatalog.DateTimeUsageRecommendationRule,
                identifierName.Identifier.GetLocation(),
                identifierName.Identifier.ValueText));
    }

    /// <summary>
    /// DateTime参照か判定します。
    /// </summary>
    /// <param name="context">解析コンテキストです。</param>
    /// <param name="identifierName">識別子名です。</param>
    /// <returns>DateTime参照の場合は <see langword="true" /> を返します。</returns>
    private static bool IsDateTimeReference(SyntaxNodeAnalysisContext context, IdentifierNameSyntax identifierName)
    {
        // var は推論結果の型に束縛されますが、型名を明示した箇所ではありません。
        if (identifierName.IsVar && context.SemanticModel.GetAliasInfo(identifierName, context.CancellationToken) is null)
        {
            return false;
        }

        ISymbol? symbol = context.SemanticModel.GetSymbolInfo(identifierName, context.CancellationToken).Symbol;
        return symbol is ITypeSymbol { SpecialType: SpecialType.System_DateTime }
            or IAliasSymbol { Target: ITypeSymbol { SpecialType: SpecialType.System_DateTime } };
    }
}
