using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Boxing;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// ローカル変数や引数で、値型のまま扱えるボックス化を検査します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AvoidableBoxingAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticCatalog.AvoidableBoxingRule);

    /// <summary>
    /// 同一ブロック内の格納先と利用方法をまとめて確認します。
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
            INamedTypeSymbol? list = start.Compilation.GetTypeByMetadataName("System.Collections.Generic.List`1");
            start.RegisterOperationBlockAction(block => AnalyzeBlock(block, list));
        });
    }

    /// <summary>
    /// 異なる型の混在や格納先の受け渡しが後続する場合は、先行する書き込みも含めて報告を見送ります。
    /// </summary>
    private static void AnalyzeBlock(OperationBlockAnalysisContext context, INamedTypeSymbol? list)
    {
        Dictionary<ILocalSymbol, LocalBoxingStorage>? locals = null;
        foreach (IOperation root in context.OperationBlocks)
        {
            if (!ProductionCodeFilter.IsProductionCode(root.Syntax.SyntaxTree, context.Compilation))
            {
                continue;
            }

            foreach (IOperation operation in root.DescendantsAndSelf())
            {
                context.CancellationToken.ThrowIfCancellationRequested();
                switch (operation)
                {
                    case IVariableDeclaratorOperation declaration when !declaration.IsImplicit:
                        LocalBoxingStorage? storage = LocalBoxingStorage.TryCreate(declaration, list);
                        if (storage is not null)
                        {
                            locals ??= new Dictionary<ILocalSymbol, LocalBoxingStorage>(SymbolEqualityComparer.Default);
                            locals[declaration.Symbol] = storage;
                        }

                        break;
                    case ILocalReferenceOperation reference when locals is not null
                        && locals.TryGetValue(reference.Local, out LocalBoxingStorage? target):
                        if (!target.Observe(reference))
                        {
                            locals.Remove(reference.Local);
                        }

                        break;
                    case IConversionOperation { IsImplicit: false } conversion
                        when BoxingConversion.HasValueOverload(conversion):
                        Report(context, conversion.Operand);
                        break;
                }
            }
        }

        if (locals is not null)
        {
            foreach (LocalBoxingStorage storage in locals.Values)
            {
                foreach (IOperation value in storage.Values)
                {
                    Report(context, value);
                }
            }
        }
    }

    /// <summary>
    /// 明示的なキャストがある場合も変換前の式に報告します。
    /// </summary>
    private static void Report(OperationBlockAnalysisContext context, IOperation value)
    {
        context.ReportDiagnostic(Diagnostic.Create(
            DiagnosticCatalog.AvoidableBoxingRule,
            value.Syntax.GetLocation(),
            value.Type!.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)));
    }
}
