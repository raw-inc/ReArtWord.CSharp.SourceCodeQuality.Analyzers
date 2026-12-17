using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;

/// <summary>
/// 三項演算子の解析と修正で使う表示桁を求めます。
/// </summary>
internal static class TernaryDisplay
{
    /// <summary>
    /// 行頭から演算子の直前までの表示幅を合計し、端数を最後に切り上げます。
    /// </summary>
    /// <param name="text">ソーステキストです。</param>
    /// <param name="position">演算子の開始位置です。</param>
    /// <param name="fullWidth">全角1文字の表示幅です。</param>
    /// <returns>0始まりの表示桁です。</returns>
    internal static decimal GetDisplayColumn(SourceText text, LinePosition position, decimal fullWidth)
    {
        int start = text.Lines[position.Line].Start;
        return decimal.Ceiling(DisplayWidth.Measure(text, new TextSpan(start, position.Character), fullWidth));
    }
}
