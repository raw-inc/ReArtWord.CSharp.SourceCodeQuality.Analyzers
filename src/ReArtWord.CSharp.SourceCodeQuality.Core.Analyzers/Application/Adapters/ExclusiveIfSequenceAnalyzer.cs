using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.ControlFlow;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// 同じ変数を異なる定数と比較する、一連の独立したif文を検査します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExclusiveIfSequenceAnalyzer : DiagnosticAnalyzer
{
    private const int MinimumCount = 3;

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
        context.RegisterOperationAction(AnalyzeStatements, OperationKind.Block, OperationKind.SwitchCase);
    }

    /// <summary>
    /// elseのないif文が3つ以上続く箇所に絞ってから、条件と制御フローを確認します。
    /// </summary>
    private static void AnalyzeStatements(OperationAnalysisContext context)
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

                AnalyzeSequence(context, model, statements, start, end);
            }

            start = end + 1;
        }
    }

    /// <summary>
    /// 比較対象の切り替わりとガード節を境界とし、定数の重複がない区間だけを報告します。
    /// </summary>
    private static void AnalyzeSequence(
        OperationAnalysisContext context,
        SemanticModel model,
        ImmutableArray<IOperation> statements,
        int start,
        int end)
    {
        HashSet<decimal> values = [];
        ISymbol? subject = null;
        for (int index = start; index <= end; index++)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            ISymbol? next = null;
            decimal value = 0;
            if (index < end)
            {
                IConditionalOperation current = (IConditionalOperation)statements[index];
                next = ExclusiveIfCondition.GetSubject(current.Condition, out value);
                if (next is not null && !CanContinue(model, (IfStatementSyntax)current.Syntax))
                {
                    next = null;
                }
            }

            if (!SymbolEqualityComparer.Default.Equals(subject, next))
            {
                int count = index - start;
                if (subject is not null && MinimumCount <= count && values.Count == count)
                {
                    ReportIfStable(context, model, statements, start, index, subject);
                }

                subject = next;
                start = index;
                values.Clear();
            }

            if (next is not null)
            {
                values.Add(value);
            }
        }
    }

    /// <summary>
    /// 条件成立時に後続の判定へ進める経路があるか調べます。
    /// 外側のループなどを抜けるbreakは、switchで囲むと飛び先が変わります。
    /// </summary>
    private static bool CanContinue(SemanticModel model, IfStatementSyntax statement)
    {
        return model.AnalyzeControlFlow(statement.Statement) is { Succeeded: true, EndPointIsReachable: true } flow
            && flow.EntryPoints.IsEmpty
            && !flow.ExitPoints.Any(static exit => exit is BreakStatementSyntax or GotoStatementSyntax);
    }

    /// <summary>
    /// 比較対象を一度だけ評価しても分岐が変わらないと判断できる場合に限り、先頭のifを示します。
    /// </summary>
    private static void ReportIfStable(
        OperationAnalysisContext context,
        SemanticModel model,
        ImmutableArray<IOperation> statements,
        int start,
        int end,
        ISymbol subject)
    {
        IfStatementSyntax first = (IfStatementSyntax)statements[start].Syntax;
        IfStatementSyntax last = (IfStatementSyntax)statements[end - 1].Syntax;
        if (model.AnalyzeDataFlow(first, last) is not { Succeeded: true } flow
            || flow.WrittenInside.Contains(subject, SymbolEqualityComparer.Default)
            || flow.CapturedOutside.Contains(subject, SymbolEqualityComparer.Default)
            || flow.UnsafeAddressTaken.Contains(subject, SymbolEqualityComparer.Default)
            || HasIndirectAccess(context, flow, subject))
        {
            return;
        }

        bool allowExpression = context.Compilation is CSharpCompilation { LanguageVersion: >= LanguageVersion.CSharp8 }
            && CanSelectValue(statements, start, end, flow);
        context.ReportDiagnostic(Diagnostic.Create(
            DiagnosticCatalog.ExclusiveIfSequenceRule,
            first.IfKeyword.GetLocation(),
            end - start,
            allowExpression ? "switch 文または switch 式" : "switch 文"));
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
