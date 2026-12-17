using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// メソッド宣言の仮引数をまとめられる場合に、不要な改行を報告します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DeclarationWrapAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [DiagnosticCatalog.DeclarationWrapRule];

    /// <inheritdoc />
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
            DeclarationLayout layout = new(start.Options, start.CancellationToken);
            start.RegisterSyntaxNodeAction(node => Analyze(node, layout), SyntaxKind.MethodDeclaration);
        });
    }

    /// <summary>
    /// 取り除く改行コードだけを診断位置にします。
    /// </summary>
    private static void Analyze(SyntaxNodeAnalysisContext context, DeclarationLayout layout)
    {
        MethodDeclarationSyntax method = (MethodDeclarationSyntax)context.Node;
        SourceText text = method.SyntaxTree.GetText(context.CancellationToken);
        if (layout.Measure(method, text, context.CancellationToken) is not { } list
            || !ProductionCodeFilter.IsProductionOrTargetTestCode(method.SyntaxTree, context.Compilation))
        {
            return;
        }

        foreach (var join in list.FindJoins())
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticCatalog.DeclarationWrapRule, Location.Create(method.SyntaxTree, join.Break),
                DiagnosticCatalog.DeclarationWrapMessage(list.Kind)));
        }
    }
}
