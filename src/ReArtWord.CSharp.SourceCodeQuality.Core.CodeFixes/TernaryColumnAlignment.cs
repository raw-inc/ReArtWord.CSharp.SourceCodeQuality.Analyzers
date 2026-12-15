using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Configuration;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;

/// <summary>
/// 別の編集で疑問符の表示桁が変わった場合に、整列済みのコロンの字下げを保ちます。
/// </summary>
internal static class TernaryColumnAlignment
{
    /// <summary>
    /// 編集前後で三項演算子の数と順序が変わらない修正を対象にします。
    /// 改名などで字下げを変更できない場合や、安全に揃えられない場合は候補を返しません。
    /// </summary>
    public static async Task<Document?> PreserveAsync(
        Document original, Document updated, CancellationToken cancellationToken, bool allowIndentChange = true)
    {
        SyntaxNode? before = await original.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (before is null)
        {
            return null;
        }

        var previous = InColonOrder(before);
        if (previous.Length == 0)
        {
            return updated;
        }

        SyntaxNode? after = await updated.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (after is null)
        {
            return null;
        }

        var current = InColonOrder(after);
        if (previous.Length != current.Length)
        {
            return null;
        }

        SourceText oldText = await original.GetTextAsync(cancellationToken).ConfigureAwait(false);
        SourceText newText = await updated.GetTextAsync(cancellationToken).ConfigureAwait(false);
        decimal width = AnalyzerConfigurationReader.GetFullWidthCharacterWidth(original.Project.AnalyzerOptions, cancellationToken);
        SemanticModel? model = null;
        CallerArgumentExpressionGuard? caller = null;
        List<TextChange> changes = [];
        Dictionary<int, int> shifts = [];

        for (int i = 0; i < current.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ConditionalExpressionSyntax prior = previous[i];
            ConditionalExpressionSyntax next = current[i];
            if (prior.ContainsDiagnostics || next.ContainsDiagnostics || !InterpolationLayout.CanInsertLineBreak(prior))
            {
                continue;
            }

            LinePosition question = newText.Lines.GetLinePosition(next.QuestionToken.SpanStart);
            LinePosition colon = newText.Lines.GetLinePosition(next.ColonToken.SpanStart);
            // 同じ行で偽側の式が続くときは、先に決めたコロンの移動量も加算します。
            shifts.TryGetValue(question.Line, out int inherited);
            decimal target = TernaryDisplay.GetDisplayColumn(newText, question, width) + inherited;
            decimal indent = TernaryDisplay.GetDisplayColumn(newText, colon, width);
            if (target == indent || !WasAligned(prior, oldText, width))
            {
                continue;
            }

            model ??= await original.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
            if (model is null)
            {
                return null;
            }

            if (!IsEnabled(prior, model.Compilation))
            {
                continue;
            }

            TextSpan leading = TextSpan.FromBounds(newText.Lines[colon.Line].Start, next.ColonToken.SpanStart);
            caller ??= new CallerArgumentExpressionGuard(model, cancellationToken);
            if (!allowIndentChange || question.Line == colon.Line || target is < 0 or > 65536
                || !newText.ToString(leading).All(static c => c == ' ')
                || caller.IsCaptured(before, prior.ColonToken.Span))
            {
                return null;
            }

            changes.Add(new TextChange(leading, new string(' ', (int)target)));
            shifts[colon.Line] = (int)target - leading.Length;
        }

        return changes.Count == 0 ? updated : updated.WithText(newText.WithChanges(changes));
    }

    /// <summary>
    /// 入れ子の深さにかかわらず、行頭の字下げが決まる順に処理します。
    /// </summary>
    private static ConditionalExpressionSyntax[] InColonOrder(SyntaxNode root) =>
        root.DescendantNodes().OfType<ConditionalExpressionSyntax>().OrderBy(static c => c.ColonToken.SpanStart).ToArray();

    /// <summary>
    /// 編集前からずれていたコロンや、同じ行にあるコロンは RAW456 自身の修正に委ねます。
    /// </summary>
    private static bool WasAligned(ConditionalExpressionSyntax expression, SourceText text, decimal width)
    {
        LinePosition question = text.Lines.GetLinePosition(expression.QuestionToken.SpanStart);
        LinePosition colon = text.Lines.GetLinePosition(expression.ColonToken.SpanStart);
        return question.Line != colon.Line
            && TernaryDisplay.GetDisplayColumn(text, question, width) == TernaryDisplay.GetDisplayColumn(text, colon, width)
            && string.IsNullOrWhiteSpace(text.ToString(TextSpan.FromBounds(text.Lines[colon.Line].Start, expression.ColonToken.SpanStart)));
    }

    /// <summary>
    /// ファイル別設定と pragma などの抑制は、コロンの元の位置で判定します。
    /// </summary>
    private static bool IsEnabled(ConditionalExpressionSyntax expression, Compilation compilation)
    {
        // 実際には報告せず、RAW456 と同じ ID・カテゴリ・重大度で Roslyn の抑制判定だけを利用します。
        Diagnostic diagnostic = Diagnostic.Create("RAW456", "可読性", string.Empty, DiagnosticSeverity.Error,
            DiagnosticSeverity.Error, isEnabledByDefault: true, warningLevel: 0, location: expression.ColonToken.GetLocation());
        return CompilationWithAnalyzers.GetEffectiveDiagnostics(ImmutableArray.Create(diagnostic), compilation)
            .Any(static item => !item.IsSuppressed);
    }
}
