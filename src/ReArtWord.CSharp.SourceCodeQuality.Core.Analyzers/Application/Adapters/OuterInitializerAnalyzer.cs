using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// コンストラクターの閉じ丸括弧と外側の初期化子の間にある空白を検出します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OuterInitializerAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [DiagnosticCatalog.OuterInitializerRule];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.ObjectCreationExpression, SyntaxKind.ImplicitObjectCreationExpression);
    }

    /// <summary>
    /// 空白区間全体をRAW467で修正する場合に限り、同じ区間のタブ、連続スペース、空行の診断を省きます。
    /// </summary>
    internal static bool CoversPosition(SyntaxNodeAnalysisContext context, SyntaxToken token, int position)
    {
        if (token.Kind() is not (SyntaxKind.CloseParenToken or SyntaxKind.OpenBraceToken)
            || token.Parent?.Parent is not BaseObjectCreationExpressionSyntax creation
            || GetDiagnostic(creation, context.CancellationToken) is not { } diagnostic
            || !diagnostic.Location.SourceSpan.Contains(position))
        {
            return false;
        }

        // ファイル別設定や pragma で無効な箇所では従来の整形を維持します。
        return CompilationWithAnalyzers.GetEffectiveDiagnostics(ImmutableArray.Create(diagnostic), context.Compilation)
            .Any(static item => !item.IsSuppressed);
    }

    /// <summary>
    /// 利用先のテストコードも検査します。
    /// </summary>
    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is BaseObjectCreationExpressionSyntax creation
            && GetDiagnostic(creation, context.CancellationToken) is { } diagnostic
            && ProductionCodeFilter.IsProductionOrTargetTestCode(creation.SyntaxTree, context.Compilation))
        {
            context.ReportDiagnostic(diagnostic);
        }
    }

    /// <summary>
    /// 他の書式規則からも同じ位置で抑制の有無を確認できるようにします。
    /// </summary>
    private static Diagnostic? GetDiagnostic(BaseObjectCreationExpressionSyntax creation, CancellationToken cancellationToken) =>
        OuterInitializerLayout.GetGap(creation, cancellationToken) is { } gap
            ? Diagnostic.Create(DiagnosticCatalog.OuterInitializerRule, Location.Create(creation.SyntaxTree, gap))
            : null;
}
