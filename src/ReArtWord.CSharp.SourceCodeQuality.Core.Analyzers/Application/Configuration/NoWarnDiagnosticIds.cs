using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Domain.Configuration;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Configuration;

/// <summary>
/// NoWarn の診断IDと、文字参照を展開する前の XML 上の範囲を取得します。
/// </summary>
internal static class NoWarnDiagnosticIds
{
    private static readonly Regex TokenRegex = new(
        @"\$\([^)]+\)|[A-Za-z]+[0-9]{3,4}[A-Za-z]?",
        RegexOptions.Compiled);

    /// <summary>
    /// コメントを除くテキストから、プロパティ参照以外の診断IDを列挙します。
    /// </summary>
    public static IEnumerable<(string Id, TextSpan Span)> Read(SourceText source, CancellationToken cancellationToken)
    {
        string content = source.ToString();
        XDocument? document = AnalyzerConfigurationReader.ReadConfigurationDocument(content, LoadOptions.SetLineInfo);
        if (document is null)
        {
            yield break;
        }

        foreach (XElement element in document.Descendants())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!element.Name.LocalName.Equals("NoWarn", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (XText text in element.Nodes().OfType<XText>())
            {
                IXmlLineInfo position = text;
                int offset = source.Lines[position.LineNumber - 1].Start + position.LinePosition - 1;
                int index = 0;
                foreach (Match token in TokenRegex.Matches(text.Value))
                {
                    if (!DiagnosticIdPolicy.IsValidDiagnosticId(token.Value))
                    {
                        continue;
                    }

                    // ID ごとに先頭から走査し直さず、直前の終了位置から読み進めます。
                    int start = AdvanceTo(token.Index);
                    int end = AdvanceTo(token.Index + token.Length);
                    yield return (token.Value, TextSpan.FromBounds(start, end));
                }

                int AdvanceTo(int target)
                {
                    while (index < target)
                    {
                        if (content[offset] == '&' && text is not XCData)
                        {
                            // 検証済みの XML なので参照は必ずセミコロンで終わります。
                            offset = content.IndexOf(';', offset) + 1;
                            index += char.IsHighSurrogate(text.Value[index]) ? 2 : 1;
                        }
                        else
                        {
                            // XML では CRLF が1文字の改行に正規化されます。
                            offset += content[offset] == '\r' && content[offset + 1] == '\n' ? 2 : 1;
                            index++;
                        }
                    }

                    return offset;
                }
            }
        }
    }
}
