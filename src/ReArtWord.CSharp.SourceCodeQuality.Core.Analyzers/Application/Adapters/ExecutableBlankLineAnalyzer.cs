using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// 実行ブロック内の連続空行を検証するAnalyzerです。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExecutableBlankLineAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticCatalog.ExecutableBlankLineRule);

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
        context.RegisterSyntaxNodeAction(AnalyzeBlock, SyntaxKind.Block);
    }

    /// <summary>
    /// ブロックを解析します。
    /// </summary>
    /// <param name="context">構文ノード解析コンテキストです。</param>
    private static void AnalyzeBlock(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not BlockSyntax block)
        {
            return;
        }

        if (!IsExecutableRootBlock(block))
        {
            return;
        }

        if (!ProductionCodeFilter.IsProductionOrTargetTestCode(block.SyntaxTree, context.SemanticModel.Compilation))
        {
            return;
        }

        SourceText sourceText = block.SyntaxTree.GetText(context.CancellationToken);
        AnalyzeBlankLines(context, sourceText, block);
    }

    /// <summary>
    /// コードの改行だけを数え、文字列やコメント、無効コードの内部にある空行を除外します。
    /// </summary>
    private static void AnalyzeBlankLines(SyntaxNodeAnalysisContext context, SourceText sourceText, BlockSyntax block)
    {
        int previousBlankLine = -2;
        int streak = 0;
        foreach (SyntaxTrivia trivia in block.DescendantTrivia(block.Span, ShouldDescend))
        {
            if (!trivia.IsKind(SyntaxKind.EndOfLineTrivia))
            {
                continue;
            }

            context.CancellationToken.ThrowIfCancellationRequested();
            TextLine line = sourceText.Lines.GetLineFromPosition(trivia.SpanStart);
            if (!IsBlankLine(sourceText, line))
            {
                continue;
            }

            streak = line.LineNumber == previousBlankLine + 1 ? streak + 1 : 1;
            previousBlankLine = line.LineNumber;
            if (streak == 2 && !OuterInitializerAnalyzer.CoversPosition(context, trivia.Token, line.Start))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticCatalog.ExecutableBlankLineRule,
                    Location.Create(block.SyntaxTree, new TextSpan(line.Start, 0))));
            }
        }

        // ラムダやローカル関数の本体には別の解析が走るため、ここでは中に入りません。
        bool ShouldDescend(SyntaxNode node) =>
            node == block || node is not BlockSyntax nested || !IsExecutableRootBlock(nested);
    }

    /// <summary>
    /// 独立して空行を検査する実行ブロックか判定します。
    /// </summary>
    private static bool IsExecutableRootBlock(BlockSyntax block)
    {
        return block.Parent is BaseMethodDeclarationSyntax
            or AccessorDeclarationSyntax
            or LocalFunctionStatementSyntax
            or AnonymousFunctionExpressionSyntax;
    }

    /// <summary>
    /// 行の文字列を作らずに、改行の前が空白だけか確認します。
    /// </summary>
    private static bool IsBlankLine(SourceText text, TextLine line)
    {
        for (int index = line.Start; index < line.End; index++)
        {
            if (!char.IsWhiteSpace(text[index]))
            {
                return false;
            }
        }

        return true;
    }
}
