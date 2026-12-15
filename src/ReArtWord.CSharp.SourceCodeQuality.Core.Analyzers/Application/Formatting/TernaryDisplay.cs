using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Domain.Formatting;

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
        int end = start + position.Character;
        int wide = 0;
        int narrow = 0;
        for (int index = start; index < end; index++)
        {
            char current = text[index];
            int codePoint = current;
            if (char.IsHighSurrogate(current) && index + 1 < end && char.IsLowSurrogate(text[index + 1]))
            {
                codePoint = char.ConvertToUtf32(current, text[++index]);
            }

            if (EastAsianWidth.IsWide(codePoint))
            {
                wide++;
            }
            else
            {
                narrow++;
            }
        }

        // ソース全体より大きな幅は整列の結果に影響しないため、乗算のオーバーフローを防ぎます。
        return narrow + decimal.Ceiling(wide * Math.Min(fullWidth, int.MaxValue));
    }
}
