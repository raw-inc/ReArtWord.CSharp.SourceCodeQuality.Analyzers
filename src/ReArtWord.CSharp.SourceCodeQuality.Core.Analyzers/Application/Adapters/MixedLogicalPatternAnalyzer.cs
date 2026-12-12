using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// 論理パターンの括弧を検査します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MixedLogicalPatternAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticCatalog.MixedLogicalPatternRule);

    /// <summary>
    /// 論理パターンの括弧の検査を登録します。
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
        context.RegisterSyntaxNodeAction(AnalyzePattern, SyntaxKind.AndPattern);
    }

    /// <summary>
    /// orの選択肢に直接現れるandのまとまりを1回だけ報告します。
    /// </summary>
    /// <param name="context">構文ノードの解析コンテキストです。</param>
    private static void AnalyzePattern(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not BinaryPatternSyntax pattern
            || !pattern.Parent.IsKind(SyntaxKind.OrPattern)
            || pattern.Left.IsMissing || pattern.Right.IsMissing
            || !ProductionCodeFilter.IsProductionOrTargetTestCode(pattern.SyntaxTree, context.Compilation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(DiagnosticCatalog.MixedLogicalPatternRule, pattern.GetLocation()));
    }
}
