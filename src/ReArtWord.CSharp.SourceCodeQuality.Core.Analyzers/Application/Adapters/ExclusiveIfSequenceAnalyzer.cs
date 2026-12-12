using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.ControlFlow;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// 同じ変数を異なる定数と比較する、一連の独立したif文を検査します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExclusiveIfSequenceAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticCatalog.ExclusiveIfSequenceRule);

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
    /// 排他的な区間ごとに、各分岐の処理に応じたswitchの書き方を案内します。
    /// </summary>
    private static void AnalyzeSequence(OperationAnalysisContext context, IfSequence sequence)
    {
        foreach ((int start, int end, DataFlowAnalysis flow) in sequence.GetExclusiveRanges(context))
        {
            IfStatementSyntax first = (IfStatementSyntax)sequence.Statements[start].Syntax;
            bool allowExpression = context.Compilation is CSharpCompilation { LanguageVersion: >= LanguageVersion.CSharp8 }
                && CanSelectValue(sequence.Statements, start, end, flow);
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticCatalog.ExclusiveIfSequenceRule,
                first.IfKeyword.GetLocation(),
                end - start,
                allowExpression ? "switch 文または switch 式" : "switch 文"));
        }
    }

    /// <summary>
    /// すべての分岐が同じ変数への代入だけで、未一致時には元の値を使えるかを確認します。
    /// </summary>
    private static bool CanSelectValue(ImmutableArray<IOperation> statements, int start, int end, DataFlowAnalysis flow)
    {
        ISymbol? destination = GetDestination(statements[start]);
        if (destination is null || !flow.DefinitelyAssignedOnEntry.Contains(destination, SymbolEqualityComparer.Default)
            || flow.Captured.Contains(destination, SymbolEqualityComparer.Default))
        {
            return false;
        }

        for (int index = start + 1; index < end; index++)
        {
            if (!SymbolEqualityComparer.Default.Equals(destination, GetDestination(statements[index])))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 同じ型の値を単純代入している分岐から、代入先の変数を取り出します。
    /// </summary>
    private static ISymbol? GetDestination(IOperation statement)
    {
        IOperation body = ((IConditionalOperation)statement).WhenTrue;
        if (body is IBlockOperation { Operations.Length: 1 } block)
        {
            body = block.Operations[0];
        }

        return body is IExpressionStatementOperation { Operation: ISimpleAssignmentOperation { IsRef: false } assignment }
            && assignment.Value is not IConversionOperation { IsImplicit: true, Conversion.IsIdentity: false }
            ? ExclusiveIfCondition.GetVariable(assignment.Target)
            : null;
    }
}
