using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Domain.Formatting;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;

/// <summary>
/// カンマ区切りのリストから、要素内の表記を変えずに取り除ける改行を探します。
/// </summary>
internal sealed class SeparatedListLayout
{
    private const int AfterOpen = 1;
    private readonly SourceText text;
    private readonly SeparatedListWidth width;
    private readonly List<(TextChange Change, TextSpan Break)> gaps = [];

    private SeparatedListLayout(SourceText text, decimal prefixWidth, int threshold)
    {
        this.text = text;
        width = new SeparatedListWidth(prefixWidth, threshold);
    }

    /// <summary>
    /// 1行にまとめる範囲を取得します。
    /// </summary>
    internal ListWrapKind Kind => width.Kind;

    /// <summary>
    /// 名前と括弧の間、各要素の直前、閉じ括弧の直前を順に記録します。
    /// </summary>
    internal static SeparatedListLayout? Measure<T>(
        SourceText text, TextSpan name, SyntaxToken open, SeparatedSyntaxList<T> items, SyntaxToken close,
        int threshold, decimal fullWidth, CancellationToken cancellationToken)
        where T : SyntaxNode
    {
        if (text.Lines.GetLineFromPosition(name.Start).End < name.End)
        {
            return null;
        }

        SeparatedListLayout layout = new(text, DisplayWidth.Measure(text, name, fullWidth) + 1, threshold);
        if (!layout.AddGap(name.End, open.SpanStart))
        {
            return null;
        }

        int previous = open.Span.End;
        for (int i = 0; i < items.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TextSpan item = items[i].Span;
            if (!layout.AddGap(previous, item.Start, i == 0 ? default : items.GetSeparator(i - 1)))
            {
                return null;
            }

            int gap = layout.gaps.Count - 1;
            decimal? itemWidth = text.Lines.GetLineFromPosition(item.Start).End < item.End
                ? null : DisplayWidth.Measure(text, item, fullWidth);
            layout.width.AddItem(gap, !layout.gaps[gap].Break.IsEmpty, itemWidth);
            previous = item.End;
        }

        return layout.AddGap(previous, close.SpanStart) ? layout : null;
    }

    /// <summary>
    /// 全体をまとめる場合は、開き括弧の直後に残す改行を除き、取り除く最初の改行だけを示します。
    /// </summary>
    internal IEnumerable<(TextSpan Break, int Gap)> FindJoins(Func<TextSpan, bool>? select = null)
    {
        if (Kind == ListWrapKind.Adjacent)
        {
            foreach (int gap in width.JoinableGaps(select is null ? null : index => select(gaps[index].Break)))
            {
                yield return (gaps[gap].Break, gap);
            }

            yield break;
        }

        for (int i = 0; i < gaps.Count; i++)
        {
            TextSpan lineBreak = gaps[i].Break;
            if (!lineBreak.IsEmpty && (Kind == ListWrapKind.SingleLine || i != AfterOpen))
            {
                if (select is null || select(lineBreak))
                {
                    yield return (lineBreak, i);
                }

                yield break;
            }
        }
    }

    /// <summary>
    /// 2行だけをまとめる場合はその境界だけを、全体をまとめる場合はリスト直下の空白を整えます。
    /// </summary>
    internal IEnumerable<TextChange> GetChanges(int gap)
    {
        if (Kind == ListWrapKind.Adjacent)
        {
            yield return gaps[gap].Change;
            yield break;
        }

        for (int i = 0; i < gaps.Count; i++)
        {
            TextChange change = gaps[i].Change;
            if (Kind == ListWrapKind.AfterOpen && i == AfterOpen)
            {
                if (gaps[i].Break.IsEmpty)
                {
                    // 最初の引数が開き括弧と同じ行なら、取り除く改行と次行の字下げを移します。
                    TextSpan lineBreak = gaps[gap].Break;
                    string next = text.Lines.GetLineFromPosition(lineBreak.End).ToString();
                    string indent = next.Substring(0, next.Length - next.TrimStart().Length);
                    yield return new TextChange(change.Span, text.ToString(lineBreak) + indent);
                }

                continue;
            }

            if (text.ToString(change.Span) != change.NewText)
            {
                yield return change;
            }
        }
    }

    /// <summary>
    /// カンマ以外に空白と改行しかない境界を記録し、コメントや指示行をまたぐ結合を防ぎます。
    /// </summary>
    private bool AddGap(int start, int end, SyntaxToken comma = default)
    {
        for (int i = start; i < end; i++)
        {
            if (!char.IsWhiteSpace(text[i]) && !comma.Span.Contains(i))
            {
                return false;
            }
        }

        TextLine line = text.Lines.GetLineFromPosition(start);
        TextSpan lineBreak = line.End < end ? TextSpan.FromBounds(line.End, line.EndIncludingLineBreak) : default;
        gaps.Add((new TextChange(TextSpan.FromBounds(start, end), comma.RawKind == 0 ? string.Empty : ", "), lineBreak));
        return true;
    }
}
