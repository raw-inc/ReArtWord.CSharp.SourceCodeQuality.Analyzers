using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// コメント直前の空行ルールを検証するAnalyzerです。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CommentSpacingAnalyzer : DiagnosticAnalyzer
{
    private static readonly Regex OpenBraceLineRegex = new(
        "\\{\\s*(//.*)?$",
        RegexOptions.Compiled);

    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(
            DiagnosticCatalog.CommentBlankLineRequiredRule,
            DiagnosticCatalog.CommentBlankLineForbiddenAfterIndentRule);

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
        context.RegisterSyntaxNodeAction(AnalyzeCompilationUnit, SyntaxKind.CompilationUnit);
    }

    /// <summary>
    /// コンパイル単位を解析します。
    /// </summary>
    /// <param name="context">構文ノード解析コンテキストです。</param>
    private static void AnalyzeCompilationUnit(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not CompilationUnitSyntax compilationUnit)
        {
            return;
        }

        if (!ProductionCodeFilter.IsProductionOrTargetTestCode(compilationUnit.SyntaxTree, context.SemanticModel.Compilation))
        {
            return;
        }

        SourceText sourceText = compilationUnit.SyntaxTree.GetText(context.CancellationToken);
        int lastCommentLine = -2;
        foreach (SyntaxTrivia trivia in EnumerateCommentTrivia(compilationUnit))
        {
            if (!IsStandaloneComment(sourceText, trivia.SpanStart))
            {
                continue;
            }

            int startLine = sourceText.Lines.GetLineFromPosition(trivia.SpanStart).LineNumber;
            if (lastCommentLine + 1 < startLine)
            {
                EvaluateCommentSpacing(context, sourceText, startLine);
            }

            // 複数行のコメントや XML コメントの各行を、別のコメント群として数えないようにします。
            int endLine = sourceText.Lines.GetLineFromPosition(trivia.Span.End - 1).LineNumber;
            lastCommentLine = Math.Max(lastCommentLine, endLine);
        }
    }

    /// <summary>
    /// 空行不足ならコメント行の先頭、過剰なら取り除く空行だけを示します。
    /// </summary>
    private static void EvaluateCommentSpacing(SyntaxNodeAnalysisContext context, SourceText sourceText, int lineNumber)
    {
        int previous = lineNumber - 1;
        while (previous >= 0 && IsBlankLine(sourceText, previous))
        {
            previous--;
        }

        if (previous < 0)
        {
            return;
        }

        // 「}; // {」のような行末コメントの波括弧は、ブロックの開始ではありません。
        TextLine before = sourceText.Lines[previous];
        Match match = OpenBraceLineRegex.Match(before.ToString().TrimEnd());
        bool afterBrace = match.Success && context.Node.FindToken(before.Start + match.Index).IsKind(SyntaxKind.OpenBraceToken);
        int required = afterBrace ? 0 : 1;
        int actual = lineNumber - previous - 1;
        if (actual == required)
        {
            return;
        }

        // 通常コメントの前は1行残し、RAW430・RAW431 と同じ2つ目の空行から示します。
        int startLine = actual < required ? lineNumber : previous + 1 + required;
        TextSpan span = TextSpan.FromBounds(sourceText.Lines[startLine].Start, sourceText.Lines[lineNumber].Start);
        DiagnosticDescriptor rule = afterBrace
            ? DiagnosticCatalog.CommentBlankLineForbiddenAfterIndentRule
            : DiagnosticCatalog.CommentBlankLineRequiredRule;
        context.ReportDiagnostic(Diagnostic.Create(rule, Location.Create(context.Node.SyntaxTree, span)));
    }

    /// <summary>
    /// コメントTrivia列を列挙します。
    /// </summary>
    /// <param name="compilationUnit">コンパイル単位です。</param>
    /// <returns>コメントTrivia列です。</returns>
    private static IEnumerable<SyntaxTrivia> EnumerateCommentTrivia(CompilationUnitSyntax compilationUnit)
    {
        foreach (SyntaxTrivia trivia in compilationUnit.DescendantTrivia(descendIntoTrivia: true))
        {
            if (!IsCommentTrivia(trivia))
            {
                continue;
            }

            yield return trivia;
        }
    }

    /// <summary>
    /// コメントTriviaかどうか判定します。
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

    /// <summary>
    /// スタンドアロンコメントかどうか判定します。
    /// </summary>
    /// <param name="sourceText">ソーステキストです。</param>
    /// <param name="commentStart">コメント開始位置です。</param>
    /// <returns>スタンドアロンコメントの場合は <see langword="true" /> を返します。</returns>
    private static bool IsStandaloneComment(SourceText sourceText, int commentStart)
    {
        TextLine line = sourceText.Lines.GetLineFromPosition(commentStart);
        if (commentStart <= line.Start)
        {
            return true;
        }

        string beforeComment = sourceText.ToString(TextSpan.FromBounds(line.Start, commentStart));
        return string.IsNullOrWhiteSpace(beforeComment);
    }

    /// <summary>
    /// 対象行が空行かどうか判定します。
    /// </summary>
    /// <param name="sourceText">ソーステキストです。</param>
    /// <param name="lineNumber">行番号です。</param>
    /// <returns>空行の場合は <see langword="true" /> を返します。</returns>
    private static bool IsBlankLine(SourceText sourceText, int lineNumber)
    {
        return string.IsNullOrWhiteSpace(sourceText.Lines[lineNumber].ToString());
    }
}
