using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// 関係パターンの比較方向を検査します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RelationalPatternDirectionAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticCatalog.RelationalPatternDirectionRule);

    /// <summary>
    /// 関係パターンの比較方向の検査を登録します。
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
        context.RegisterSyntaxNodeAction(AnalyzePattern, SyntaxKind.RelationalPattern);
    }

    /// <summary>
    /// 小さい値が右側に来る関係演算子を報告します。
    /// </summary>
    /// <param name="context">構文ノードの解析コンテキストです。</param>
    private static void AnalyzePattern(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not RelationalPatternSyntax pattern
            || pattern.OperatorToken.Kind() is not (SyntaxKind.GreaterThanToken or SyntaxKind.GreaterThanEqualsToken)
            || pattern.Expression.IsMissing
            || !ProductionCodeFilter.IsProductionOrTargetTestCode(pattern.SyntaxTree, context.Compilation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(DiagnosticCatalog.RelationalPatternDirectionRule, pattern.OperatorToken.GetLocation()));
    }
}
