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
/// 複数行の初期化子やブロック形式のラムダで終わる文と、次の文の間の空行を検査します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StatementSpacingAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [DiagnosticCatalog.StatementSpacingRule];

    /// <summary>
    /// 同じブロック、同じ switch セクション、またはトップレベルに並ぶ文を対象にします。
    /// </summary>
    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeStatements, SyntaxKind.Block, SyntaxKind.SwitchSection, SyntaxKind.CompilationUnit);
    }

    /// <summary>
    /// 隣り合う文だけを調べ、閉じ波括弧や次の case をまたがないようにします。
    /// </summary>
    private static void AnalyzeStatements(SyntaxNodeAnalysisContext context)
    {
        SyntaxTree tree = context.Node.SyntaxTree;
        if (!ProductionCodeFilter.IsProductionOrTargetTestCode(tree, context.Compilation))
        {
            return;
        }

        SourceText text = tree.GetText(context.CancellationToken);
        if (context.Node is CompilationUnitSyntax unit)
        {
            for (int i = 1; i < unit.Members.Count; i++)
            {
                if (unit.Members[i - 1] is GlobalStatementSyntax previous && unit.Members[i] is GlobalStatementSyntax next)
                {
                    AnalyzePair(context, text, previous.Statement, next.Statement);
                }
            }

            return;
        }

        SyntaxList<StatementSyntax> statements = context.Node is BlockSyntax block
            ? block.Statements : ((SwitchSectionSyntax)context.Node).Statements;
        for (int i = 1; i < statements.Count; i++)
        {
            AnalyzePair(context, text, statements[i - 1], statements[i]);
        }
    }

    /// <summary>
    /// 行末コメントは前の文に残し、独立したコメント群は次の文とまとめます。
    /// </summary>
    private static void AnalyzePair(
        SyntaxNodeAnalysisContext context, SourceText text, StatementSyntax previous, StatementSyntax next)
    {
        context.CancellationToken.ThrowIfCancellationRequested();
        if (!EndsWithMultilineBlock(previous, text) || next.IsMissing || !InterpolationLayout.CanInsertLineBreak(previous))
        {
            return;
        }

        int anchor = next.SpanStart;
        foreach (SyntaxTrivia trivia in next.GetLeadingTrivia())
        {
            switch (trivia.Kind())
            {
                case SyntaxKind.WhitespaceTrivia:
                case SyntaxKind.EndOfLineTrivia:
                    break;
                case SyntaxKind.SingleLineCommentTrivia:
                case SyntaxKind.MultiLineCommentTrivia:
                case SyntaxKind.SingleLineDocumentationCommentTrivia:
                case SyntaxKind.MultiLineDocumentationCommentTrivia:
                    anchor = Math.Min(anchor, trivia.FullSpan.Start);
                    break;
                default:
                    // 指示行や無効コードを挟む文は連続した処理とみなしません。
                    return;
            }
        }

        // 文末の改行までが直前の文に属するため、末尾の1文字で行末コメントの最終行も判定できます。
        int lastLine = text.Lines.GetLinePosition(previous.FullSpan.End - 1).Line;
        TextLine line = text.Lines.GetLineFromPosition(anchor);
        if (line.LineNumber > lastLine + 1)
        {
            return;
        }

        int position = line.LineNumber == lastLine ? next.SpanStart : line.Start;
        Location location = Location.Create(context.Node.SyntaxTree, new TextSpan(position, 0));
        if (anchor != next.SpanStart)
        {
            // ファイル別の設定や pragma で RAW401 が無効なら、RAW432 単独でも補います。
            Diagnostic comment = Diagnostic.Create(DiagnosticCatalog.CommentBlankLineRequiredRule, location);
            if (CompilationWithAnalyzers.GetEffectiveDiagnostics(ImmutableArray.Create(comment), context.Compilation)
                .Any(static item => !item.IsSuppressed))
            {
                return;
            }
        }

        context.ReportDiagnostic(Diagnostic.Create(DiagnosticCatalog.StatementSpacingRule, location));
    }

    /// <summary>
    /// セミコロンから閉じ丸括弧だけをさかのぼり、途中の引数やチェーンの起点を除外します。
    /// </summary>
    private static bool EndsWithMultilineBlock(StatementSyntax statement, SourceText text)
    {
        if (statement is not (LocalDeclarationStatementSyntax or ExpressionStatementSyntax) || statement.ContainsDiagnostics)
        {
            return false;
        }

        SyntaxToken token = statement.GetLastToken().GetPreviousToken();
        while (token.IsKind(SyntaxKind.CloseParenToken) && token.Parent is ArgumentListSyntax or ParenthesizedExpressionSyntax)
        {
            token = token.GetPreviousToken();
        }

        if (!token.IsKind(SyntaxKind.CloseBraceToken))
        {
            return false;
        }

        SyntaxToken openBrace = token.Parent switch
        {
            InitializerExpressionSyntax initializer => initializer.OpenBraceToken,
            AnonymousObjectCreationExpressionSyntax anonymous => anonymous.OpenBraceToken,
            BlockSyntax { Parent: LambdaExpressionSyntax } body => body.OpenBraceToken,
            _ => default,
        };
        return openBrace != default
            && text.Lines.GetLinePosition(openBrace.SpanStart).Line != text.Lines.GetLinePosition(token.SpanStart).Line;
    }
}
