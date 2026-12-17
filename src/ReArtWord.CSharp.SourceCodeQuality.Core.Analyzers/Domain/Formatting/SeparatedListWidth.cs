namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Domain.Formatting;

/// <summary>
/// カンマ区切りのリストで、1行にまとめる範囲を表します。
/// </summary>
internal enum ListWrapKind
{
    SingleLine,
    AfterOpen,
    Adjacent,
}

/// <summary>
/// 名前と開き括弧の幅、要素の幅、現在の行分けから、結合できる範囲を判定します。
/// </summary>
internal sealed class SeparatedListWidth(decimal prefixWidth, int threshold)
{
    private readonly List<(int Gap, decimal Width)> rows = [];
    private decimal listWidth = 1;

    /// <summary>
    /// 全体、開き括弧の次の行、隣接する2行の順に判定します。
    /// </summary>
    internal ListWrapKind Kind => prefixWidth + listWidth <= threshold ? ListWrapKind.SingleLine
        : rows.Count > 0 && listWidth <= threshold ? ListWrapKind.AfterOpen : ListWrapKind.Adjacent;

    /// <summary>
    /// 要素の末尾にカンマまたは閉じ括弧を1桁、同じ行に次の要素があれば空白を1桁加えます。
    /// 複数行の要素は幅を指定せず、その行を結合の対象から外します。
    /// </summary>
    internal void AddItem(int gap, bool startsLine, decimal? width)
    {
        decimal item = (width ?? threshold) + 1;
        if (rows.Count == 0)
        {
            listWidth = item;
            rows.Add((gap, startsLine ? item : prefixWidth + item));
            return;
        }

        listWidth += 1 + item;
        if (startsLine)
        {
            rows.Add((gap, item));
        }
        else
        {
            var last = rows[rows.Count - 1];
            rows[rows.Count - 1] = (last.Gap, last.Width + 1 + item);
        }
    }

    /// <summary>
    /// 診断では元の2行ずつを比較し、修正では選択した行を結合した幅で次の行を判定します。
    /// </summary>
    internal IEnumerable<int> JoinableGaps(Func<int, bool>? select)
    {
        if (rows.Count < 2)
        {
            yield break;
        }

        decimal previous = rows[0].Width;
        for (int i = 1; i < rows.Count; i++)
        {
            var row = rows[i];
            decimal joined = previous + 1 + row.Width;
            if (joined <= threshold && (select is null || select(row.Gap)))
            {
                yield return row.Gap;
                previous = select is null ? row.Width : joined;
            }
            else
            {
                previous = row.Width;
            }
        }
    }
}
