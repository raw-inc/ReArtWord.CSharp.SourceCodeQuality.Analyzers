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
            context.ReportDiagnostic(CreateDiagnostic(method, list, join.Break));
        }
    }

    /// <summary>
    /// 宣言を1行にまとめる診断が、実際の改行位置で有効か確認します。
    /// </summary>
    /// <param name="compilation">診断設定を含むコンパイルです。</param>
    /// <param name="method">対象のメソッドです。</param>
    /// <param name="list">1行に収まる仮引数リストです。</param>
    /// <returns>RAW469 が改行の削除を求める場合は true です。</returns>
    internal static bool WillRemoveBreak(Compilation compilation, MethodDeclarationSyntax method, SeparatedListLayout list)
    {
        var join = list.FindJoins().FirstOrDefault();
        return !join.Break.IsEmpty && CompilationWithAnalyzers.GetEffectiveDiagnostics(
            [CreateDiagnostic(method, list, join.Break)], compilation).Any(static item => !item.IsSuppressed);
    }

    private static Diagnostic CreateDiagnostic(MethodDeclarationSyntax method, SeparatedListLayout list, TextSpan span) =>
        Diagnostic.Create(DiagnosticCatalog.DeclarationWrapRule, Location.Create(method.SyntaxTree, span),
            DiagnosticCatalog.DeclarationWrapMessage(list.Kind));
}
