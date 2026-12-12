using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.ControlFlow;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// ガード節を除く独立したif文の連続を検査します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class IndependentIfSequenceAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticCatalog.IndependentIfSequenceRule);

    /// <summary>
    /// ブロックやswitchのセクションごとに、同じ階層の文を調べます。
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
        context.RegisterOperationAction(
            static ctx => IfSequence.AnalyzeStatements(ctx, AnalyzeSequence),
            OperationKind.Block,
            OperationKind.SwitchCase);
    }

    /// <summary>
    /// RAW465の重大度設定にかかわらず、排他的な区間の前後は別々に数えます。
    /// </summary>
    private static void AnalyzeSequence(OperationAnalysisContext context, IfSequence sequence)
    {
        int start = sequence.Start;
        foreach (var range in sequence.GetExclusiveRanges(context))
        {
            AnalyzeIndependentRange(context, sequence, start, range.Start);
            start = range.End;
        }

        AnalyzeIndependentRange(context, sequence, start, sequence.End);
    }

    /// <summary>
    /// 条件成立時に必ず後続の判定を抜けるガード節で区切り、各区間の先頭に連続数を報告します。
    /// </summary>
    private static void AnalyzeIndependentRange(OperationAnalysisContext context, IfSequence sequence, int start, int end)
    {
        while (start <= end - IfSequence.MinimumCount)
        {
            int index = start;
            while (index < end && sequence.GetContinuingFlow(index) is not null)
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                index++;
            }

            int count = index - start;
            if (IfSequence.MinimumCount <= count)
            {
                IfStatementSyntax first = (IfStatementSyntax)sequence.Statements[start].Syntax;
                context.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticCatalog.IndependentIfSequenceRule,
                    first.IfKeyword.GetLocation(),
                    count));
            }

            start = index + 1;
        }
    }
}
