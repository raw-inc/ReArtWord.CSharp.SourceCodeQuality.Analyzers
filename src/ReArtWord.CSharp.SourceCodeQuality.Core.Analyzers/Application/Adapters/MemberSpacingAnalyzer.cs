using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// クラス内メンバー終端とAttribute list境界の空行ルールを検証するAnalyzerです。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MemberSpacingAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticCatalog.MemberSpacingRule);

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
        context.RegisterSyntaxNodeAction(AnalyzeClassDeclaration, SyntaxKind.ClassDeclaration);
        context.RegisterSyntaxNodeAction(AttributeListSpacingAnalysis.Analyze, SyntaxKind.AttributeList);
    }

    /// <summary>
    /// クラス宣言を解析します。
    /// </summary>
    /// <param name="context">構文ノード解析コンテキストです。</param>
    private static void AnalyzeClassDeclaration(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not ClassDeclarationSyntax classDeclaration)
        {
            return;
        }

        if (!ProductionCodeFilter.IsProductionOrTargetTestCode(classDeclaration.SyntaxTree, context.SemanticModel.Compilation))
        {
            return;
        }

        SourceText sourceText = classDeclaration.SyntaxTree.GetText(context.CancellationToken);
        SyntaxList<MemberDeclarationSyntax> members = classDeclaration.Members;
        for (int index = 1; index < members.Count; index++)
        {
            MemberDeclarationSyntax previous = members[index - 1];
            if (previous is not (MethodDeclarationSyntax { Body: not null }
                or ConstructorDeclarationSyntax { Body: not null }
                or PropertyDeclarationSyntax { AccessorList: not null }))
            {
                continue;
            }

            MemberDeclarationSyntax next = members[index];
            SyntaxToken firstToken = next.GetFirstToken();
            if (firstToken == default)
            {
                continue;
            }

            // 初期化子があるプロパティでは、閉じ波括弧ではなく末尾のセミコロンまでを宣言とします。
            int anchor = GetLeadingCommentStart(next, previous.Span.End) ?? firstToken.SpanStart;
            int? position = GetSpacingViolationPosition(sourceText, previous.Span.End, anchor);
            if (position.HasValue)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    DiagnosticCatalog.MemberSpacingRule,
                    Location.Create(classDeclaration.SyntaxTree, new TextSpan(position.Value, 0)),
                    DiagnosticCatalog.MemberSpacingMessage));
            }
        }
    }

    /// <summary>
    /// 同一行では実際の境界を、別行では空行の挿入位置または2つ目の空行の先頭を返します。
    /// </summary>
    private static int? GetSpacingViolationPosition(SourceText text, int previousEnd, int anchor)
    {
        int previousLine = text.Lines.GetLineFromPosition(previousEnd).LineNumber;
        TextLine nextLine = text.Lines.GetLineFromPosition(anchor);
        if (previousLine == nextLine.LineNumber)
        {
            return anchor;
        }

        bool foundBlankLine = false;
        for (int line = previousLine + 1; line < nextLine.LineNumber; line++)
        {
            if (!string.IsNullOrWhiteSpace(text.Lines[line].ToString()))
            {
                continue;
            }

            if (foundBlankLine)
            {
                return text.Lines[line].Start;
            }

            foundBlankLine = true;
        }

        return foundBlankLine ? null : nextLine.Start;
    }

    /// <summary>
    /// 次メンバー先頭のコメント開始位置を取得します。
    /// </summary>
    /// <param name="nextMember">次メンバーです。</param>
    /// <param name="minimumPosition">探索下限位置です。</param>
    /// <returns>開始位置です。存在しない場合は <see langword="null" /> を返します。</returns>
    private static int? GetLeadingCommentStart(MemberDeclarationSyntax nextMember, int minimumPosition)
    {
        foreach (SyntaxTrivia trivia in nextMember.GetLeadingTrivia())
        {
            if (trivia.SpanStart < minimumPosition)
            {
                continue;
            }

            if (!IsCommentTrivia(trivia))
            {
                continue;
            }

            return trivia.SpanStart;
        }

        return null;
    }

    /// <summary>
    /// コメントTriviaか判定します。
    /// </summary>
    /// <param name="trivia">対象Triviaです。</param>
    /// <returns>コメントTriviaの場合は <see langword="true" /> を返します。</returns>
    private static bool IsCommentTrivia(SyntaxTrivia trivia)
    {
        return trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia)
            || trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia)
            || trivia.IsKind(SyntaxKind.MultiLineDocumentationCommentTrivia)
            || trivia.IsKind(SyntaxKind.DocumentationCommentExteriorTrivia);
    }
}
