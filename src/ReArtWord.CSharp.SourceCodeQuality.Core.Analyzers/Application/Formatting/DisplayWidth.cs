using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Domain.Formatting;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;

/// <summary>
/// 全角文字とサロゲートペアを考慮して、指定範囲の表示幅を求めます。
/// </summary>
internal static class DisplayWidth
{
    /// <summary>
    /// 複数の範囲の幅を合算できるように、ここでは端数を丸めません。
    /// </summary>
    internal static decimal Measure(SourceText text, TextSpan span, decimal fullWidth)
    {
        int start = span.Start;
        int end = span.End;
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

        // ソース全体より大きな幅は判定結果に影響しないため、乗算のオーバーフローを防ぎます。
        return narrow + wide * Math.Min(fullWidth, int.MaxValue);
    }
}
