using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// 起動メソッドが暗黙に生成される最上位レベルのステートメントを検出します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TopLevelStatementAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticCatalog.TopLevelStatementRule);

    /// <inheritdoc/>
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
            if (start.Compilation.Options.OutputKind is OutputKind.ConsoleApplication
                or OutputKind.WindowsApplication or OutputKind.WindowsRuntimeApplication)
            {
                start.RegisterSyntaxNodeAction(AnalyzeFile, SyntaxKind.CompilationUnit);
            }
        });
    }

    /// <summary>
    /// ファイル名や型名には依存せず、起動処理の先頭だけを示します。
    /// </summary>
    /// <param name="context">対象ファイルの解析コンテキストです。</param>
    private static void AnalyzeFile(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not CompilationUnitSyntax root
            || root.SyntaxTree.Options is not CSharpParseOptions { Kind: SourceCodeKind.Regular, LanguageVersion: >= LanguageVersion.CSharp9 })
        {
            return;
        }

        foreach (MemberDeclarationSyntax member in root.Members)
        {
            if (member is not GlobalStatementSyntax statement)
            {
                continue;
            }

            if (ProductionCodeFilter.IsProductionCode(root.SyntaxTree, context.SemanticModel.Compilation))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticCatalog.TopLevelStatementRule,
                    statement.GetFirstToken().GetLocation()));
            }

            return;
        }
    }
}
