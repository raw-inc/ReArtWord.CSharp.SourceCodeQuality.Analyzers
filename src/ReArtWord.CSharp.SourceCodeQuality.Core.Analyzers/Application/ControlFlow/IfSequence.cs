using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.ControlFlow;

/// <summary>
/// 同じ階層でelseのないif文が連続する範囲と、その中で排他的に分岐する区間を調べます。
/// </summary>
internal readonly struct IfSequence
{
    /// <summary>
    /// 診断の対象となる最小の連続数です。
    /// </summary>
    public const int MinimumCount = 3;

    private readonly SemanticModel model;

    /// <summary>
    /// 連続するif文の範囲を初期化します。
    /// </summary>
    private IfSequence(SemanticModel model, ImmutableArray<IOperation> statements, int start, int end)
    {
        this.model = model;
        Statements = statements;
        Start = start;
        End = end;
    }

    /// <summary>
    /// ブロックまたはswitchセクションの文の一覧です。
    /// </summary>
    public ImmutableArray<IOperation> Statements { get; }

    /// <summary>
    /// 先頭のif文の位置です。
    /// </summary>
    public int Start { get; }

    /// <summary>
    /// 末尾のif文の次の位置です。
    /// </summary>
    public int End { get; }

    /// <summary>
    /// elseのないif文が3つ以上続く箇所に絞ってから、条件と制御フローを確認します。
    /// </summary>
    public static void AnalyzeStatements(OperationAnalysisContext context, Action<OperationAnalysisContext, IfSequence> analyze)
    {
        ImmutableArray<IOperation> statements = context.Operation is IBlockOperation block
            ? block.Operations
            : ((ISwitchCaseOperation)context.Operation).Body;
        if (statements.Length < MinimumCount || context.Operation.SemanticModel is not { } model)
        {
            return;
        }

        int start = 0;
        while (start <= statements.Length - MinimumCount)
        {
            int end = start;
            while (end < statements.Length && statements[end] is IConditionalOperation
                { Syntax: IfStatementSyntax { Else: null, ContainsDiagnostics: false } })
            {
                end++;
            }

            if (MinimumCount <= end - start)
            {
                if (!ProductionCodeFilter.IsProductionOrTargetTestCode(model.SyntaxTree, context.Compilation))
                {
                    return;
                }

                analyze(context, new IfSequence(model, statements, start, end));
            }

            start = end + 1;
        }
    }

    /// <summary>
    /// 条件成立時に後続の判定へ進める経路がある場合に、制御フローを返します。
    /// </summary>
    public ControlFlowAnalysis? GetContinuingFlow(int index)
    {
        IfStatementSyntax statement = (IfStatementSyntax)Statements[index].Syntax;
        ControlFlowAnalysis? flow = model.AnalyzeControlFlow(statement.Statement);
        return flow is { Succeeded: true, EndPointIsReachable: true } ? flow : null;
    }

    /// <summary>
    /// 比較対象が変わらず、定数の重複がない区間をRAW465の対象として切り出します。
    /// </summary>
    public IEnumerable<(int Start, int End, DataFlowAnalysis Flow)> GetExclusiveRanges(OperationAnalysisContext context)
    {
        int start = Start;
        HashSet<decimal>? values = null;
        ISymbol? subject = null;
        for (int index = start; index <= End; index++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            decimal value = 0;
            ISymbol? next = index < End ? GetSwitchSubject(index, out value)
                                        : null;

            if (!SymbolEqualityComparer.Default.Equals(subject, next))
            {
                int count = index - start;
                if (subject is not null && MinimumCount <= count && values?.Count == count
                    && GetStableFlow(context, start, index, subject) is { } flow)
                {
                    yield return (start, index, flow);
                }

                subject = next;
                start = index;
                values?.Clear();
            }

            if (next is not null)
            {
                values ??= [];
                values.Add(value);
            }
        }
    }

    /// <summary>
    /// switchにまとめても制御の流れが変わらない分岐から比較対象を取り出します。
    /// </summary>
    private ISymbol? GetSwitchSubject(int index, out decimal value)
    {
        IConditionalOperation current = (IConditionalOperation)Statements[index];
        ISymbol? subject = ExclusiveIfCondition.GetSubject(current.Condition, out value);

        // 一部の経路だけで外側を抜けるbreakも、switchで囲むと飛び先が変わります。
        if (subject is null || GetContinuingFlow(index) is not { } flow
            || !flow.EntryPoints.IsEmpty
            || flow.ExitPoints.Any(static exit => exit is BreakStatementSyntax or GotoStatementSyntax))
        {
            return null;
        }

        return subject;
    }

    /// <summary>
    /// 比較対象を一度だけ評価しても分岐が変わらない場合に、区間のデータフローを返します。
    /// </summary>
    private DataFlowAnalysis? GetStableFlow(OperationAnalysisContext context, int start, int end, ISymbol subject)
    {
        IfStatementSyntax first = (IfStatementSyntax)Statements[start].Syntax;
        IfStatementSyntax last = (IfStatementSyntax)Statements[end - 1].Syntax;
        if (model.AnalyzeDataFlow(first, last) is not { Succeeded: true } flow
            || flow.WrittenInside.Contains(subject, SymbolEqualityComparer.Default)
            || flow.CapturedOutside.Contains(subject, SymbolEqualityComparer.Default)
            || flow.UnsafeAddressTaken.Contains(subject, SymbolEqualityComparer.Default)
            || HasIndirectAccess(context, flow, subject))
        {
            return null;
        }

        return flow;
    }

    /// <summary>
    /// 区間の外で作られた別名への書き込みは、元の変数への書き込みとしては記録されません。
    /// 参照やSpanなどが流入する場合だけ、比較対象を参照で渡した箇所を確認します。
    /// </summary>
    private static bool HasIndirectAccess(OperationAnalysisContext context, DataFlowAnalysis flow, ISymbol subject)
    {
        if (!flow.DataFlowsIn.Any(static symbol => symbol is ILocalSymbol { RefKind: RefKind.Ref }
            or ILocalSymbol { Type.IsRefLikeType: true } or IParameterSymbol { Type.IsRefLikeType: true }))
        {
            return false;
        }

        IOperation root = context.Operation;
        while (root.Parent is { } parent)
        {
            root = parent;
        }

        foreach (IOperation operation in root.Descendants())
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            if (!SymbolEqualityComparer.Default.Equals(ExclusiveIfCondition.GetVariable(operation), subject))
            {
                continue;
            }

            SyntaxNode reference = operation.Syntax;
            while (reference.Parent is ParenthesizedExpressionSyntax parent)
            {
                reference = parent;
            }

            if (reference.Parent is RefExpressionSyntax || operation.Parent is IArgumentOperation { Parameter.RefKind: RefKind.Ref })
            {
                return true;
            }
        }

        return false;
    }
}
