using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Domain.Formatting;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// ブロックの開き波括弧の位置を検査します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BracePlacementAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// 連結の修正では波括弧ではなく、その直前の空白を診断位置にします。
    /// </summary>
    private static readonly ImmutableDictionary<string, string?> JoinProperties =
        ImmutableDictionary<string, string?>.Empty.Add(MethodBraceLayout.JoinProperty, null);

    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticCatalog.BlockOpenBracePlacementRule);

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
        context.RegisterCompilationStartAction(static start =>
        {
            DeclarationLayout layout = new(start.Options, start.CancellationToken);
            start.RegisterSyntaxNodeAction(
                node => AnalyzeOpenBracePlacement(node, layout),
                SyntaxKind.Block,
                SyntaxKind.SwitchStatement,
                SyntaxKind.ClassDeclaration,
                SyntaxKind.StructDeclaration,
                SyntaxKind.InterfaceDeclaration,
                SyntaxKind.EnumDeclaration,
                SyntaxKind.RecordDeclaration,
                SyntaxKind.RecordStructDeclaration,
                SyntaxKind.NamespaceDeclaration,
                SyntaxKind.AccessorList);
        });
    }

    /// <summary>
    /// 開き波括弧の配置を解析します。
    /// </summary>
    /// <param name="context">構文ノード解析コンテキストです。</param>
    /// <param name="layout">仮引数の折り返しを判定する設定です。</param>
    private static void AnalyzeOpenBracePlacement(SyntaxNodeAnalysisContext context, DeclarationLayout layout)
    {
        SyntaxToken openBraceToken = GetOpenBraceToken(context.Node);
        if (!openBraceToken.IsKind(SyntaxKind.OpenBraceToken) || openBraceToken.IsMissing)
        {
            return;
        }

        SyntaxTree? syntaxTree = openBraceToken.SyntaxTree;
        if (syntaxTree is null)
        {
            return;
        }

        if (!ProductionCodeFilter.IsProductionOrTargetTestCode(syntaxTree, context.SemanticModel.Compilation))
        {
            return;
        }

        SourceText text = syntaxTree.GetText(context.CancellationToken);
        BracePlacement placement = MethodBraceLayout.GetPlacement(openBraceToken, text, out TextSpan gap);
        if (placement == BracePlacement.Join)
        {
            // RAW469 で宣言が1行に戻る場合、直後に取り消すことになる連結は案内しません。
            if (context.Node.Parent is MethodDeclarationSyntax method
                && layout.Measure(method, text, context.CancellationToken) is { Kind: ListWrapKind.SingleLine } list
                && DeclarationWrapAnalyzer.WillRemoveBreak(context.Compilation, method, list))
            {
                return;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticCatalog.BlockOpenBracePlacementRule,
                Location.Create(syntaxTree, gap),
                JoinProperties,
                DiagnosticCatalog.OpenBraceAfterParametersMessage));
            return;
        }

        if (placement == BracePlacement.NewLine && InterpolationLayout.CanInsertLineBreak(context.Node))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DiagnosticCatalog.BlockOpenBracePlacementRule,
                openBraceToken.GetLocation(),
                DiagnosticCatalog.OpenBraceNewLineMessage));
        }
    }

    /// <summary>
    /// 対象構文の開き波括弧トークンを取得します。
    /// </summary>
    /// <param name="node">解析対象ノードです。</param>
    /// <returns>開き波括弧トークンです。</returns>
    private static SyntaxToken GetOpenBraceToken(SyntaxNode node)
    {
        return node switch
        {
            BlockSyntax block => block.OpenBraceToken,
            SwitchStatementSyntax switchStatement => switchStatement.OpenBraceToken,
            BaseTypeDeclarationSyntax typeDeclaration => typeDeclaration.OpenBraceToken,
            NamespaceDeclarationSyntax namespaceDeclaration => namespaceDeclaration.OpenBraceToken,
            AccessorListSyntax accessorList => accessorList.OpenBraceToken,
            _ => default,
        };
    }
}
