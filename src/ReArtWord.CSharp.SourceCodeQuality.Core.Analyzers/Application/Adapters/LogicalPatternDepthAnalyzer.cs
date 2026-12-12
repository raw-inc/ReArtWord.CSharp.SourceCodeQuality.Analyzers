using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// 論理パターンの階層を検査します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LogicalPatternDepthAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticCatalog.LogicalPatternDepthRule);

    /// <summary>
    /// 論理パターンの階層の検査を登録します。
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
        context.RegisterSyntaxNodeAction(AnalyzePattern, SyntaxKind.ParenthesizedPattern);
    }

    /// <summary>
    /// 条件全体を第1層とし、第4層に入る開き括弧を報告します。
    /// </summary>
    /// <param name="context">構文ノードの解析コンテキストです。</param>
    private static void AnalyzePattern(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not ParenthesizedPatternSyntax pattern
            || pattern.CloseParenToken.IsMissing
            || !IsFirstExcessGroup(pattern)
            || !ProductionCodeFilter.IsProductionOrTargetTestCode(pattern.SyntaxTree, context.Compilation))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(DiagnosticCatalog.LogicalPatternDepthRule, pattern.OpenParenToken.GetLocation()));
    }

    /// <summary>
    /// 同じパターンの中で、上限を初めて超える括弧かどうかを判定します。
    /// </summary>
    /// <param name="pattern">括弧で囲まれた条件です。</param>
    /// <returns>外側に条件をまとめる括弧が2組ある場合は <see langword="true" /> を返します。</returns>
    private static bool IsFirstExcessGroup(ParenthesizedPatternSyntax pattern)
    {
        const int maxParenthesisDepth = 2;
        int depth = 0;
        for (SyntaxNode? node = pattern.Parent; node is PatternSyntax; node = node.Parent)
        {
            if (node is not ParenthesizedPatternSyntax)
            {
                continue;
            }

            depth++;
            if (depth > maxParenthesisDepth)
            {
                return false;
            }
        }

        if (depth != maxParenthesisDepth)
        {
            return false;
        }

        // 余分な括弧やnotをたどり、単独の定数などを囲むだけの括弧と区別します。
        PatternSyntax inner = pattern.Pattern;
        while (inner is ParenthesizedPatternSyntax or UnaryPatternSyntax)
        {
            inner = inner is ParenthesizedPatternSyntax group
                ? group.Pattern
                : ((UnaryPatternSyntax)inner).Pattern;
        }

        return inner is BinaryPatternSyntax;
    }
}
