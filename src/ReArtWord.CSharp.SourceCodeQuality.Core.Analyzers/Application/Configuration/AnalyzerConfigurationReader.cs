using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Configuration;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Domain.Configuration;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Configuration;

/// <summary>
/// Analyzer設定値をAdditionalFilesから読み取るヘルパーです。
/// </summary>
internal static class AnalyzerConfigurationReader
{
    /// <summary>
    /// コンパイルの解析対象を、プロジェクト設定、共通設定、既定値の順に決定します。
    /// </summary>
    /// <param name="options">コンパイルのアナライザーオプションです。</param>
    /// <param name="cancellationToken">キャンセルトークンです。</param>
    /// <returns>各規則で使う解析対象です。</returns>
    public static TargetArchitecture GetTargetArchitecture(AnalyzerOptions options, CancellationToken cancellationToken)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        const string propertyName = AnalyzerPropertyNames.TargetArchitecture;
        return TargetArchitecturePolicy.Parse(GetLastPropertyValue(options, ".csproj", propertyName, cancellationToken))
            ?? TargetArchitecturePolicy.Parse(GetLastPropertyValue(options, ".props", propertyName, cancellationToken))
            ?? TargetArchitecture.Default;
    }

    /// <summary>
    /// RAW101の行数上限を取得します。
    /// </summary>
    /// <param name="options">Analyzerオプションです。</param>
    /// <param name="cancellationToken">キャンセル制御です。</param>
    /// <param name="defaultValue">既定値です。</param>
    /// <returns>解析した行数上限です。</returns>
    public static int GetClassLengthLimit(AnalyzerOptions options, int defaultValue, CancellationToken cancellationToken)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        return GetPositiveIntPropertyValue(
            options,
            AnalyzerPropertyNames.Raw101MaxClassLineCount,
            defaultValue,
            cancellationToken);
    }

    /// <summary>
    /// RAW130のpartial class宣言数上限を取得します。
    /// </summary>
    /// <param name="options">Analyzerオプションです。</param>
    /// <param name="cancellationToken">キャンセル制御です。</param>
    /// <param name="defaultValue">既定値です。</param>
    /// <returns>解析したpartial class宣言数上限です。</returns>
    public static int GetPartialClassDeclarationLimit(AnalyzerOptions options, int defaultValue, CancellationToken cancellationToken)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        return GetPositiveIntPropertyValue(
            options,
            AnalyzerPropertyNames.Raw130MaxPartialClassDeclarationCount,
            defaultValue,
            cancellationToken);
    }

    /// <summary>
    /// RAW455の三項演算子条件数閾値を取得します。
    /// </summary>
    /// <param name="options">Analyzerオプションです。</param>
    /// <param name="cancellationToken">キャンセル制御です。</param>
    /// <param name="defaultValue">既定値です。</param>
    /// <returns>解析した条件数閾値です。</returns>
    public static int GetTernaryConditionCountThreshold(AnalyzerOptions options, int defaultValue, CancellationToken cancellationToken)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        return GetPositiveIntPropertyValue(
            options,
            AnalyzerPropertyNames.Raw455TernaryConditionCountThreshold,
            defaultValue,
            cancellationToken);
    }

    /// <summary>
    /// RAW456・RAW468・RAW469で全角1文字に割り当てる表示幅を取得します。
    /// </summary>
    /// <param name="options">コンパイルのアナライザーオプションです。</param>
    /// <param name="cancellationToken">キャンセルトークンです。</param>
    /// <returns>半角文字を1とした幅です。有効な指定がなければ2を返します。</returns>
    public static decimal GetFullWidthCharacterWidth(AnalyzerOptions options, CancellationToken cancellationToken)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        const string name = AnalyzerPropertyNames.Raw456FullWidthCharacterWidth;
        return ReadWidth(".csproj") ?? ReadWidth(".props") ?? 2m;

        decimal? ReadWidth(string extension)
        {
            string? value = GetLastPropertyValue(options, extension, name, cancellationToken);
            return decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal width)
                && width > 0m ? width : null;
        }
    }

    /// <summary>
    /// 指定プロパティの正の整数設定値を取得します。
    /// </summary>
    /// <param name="options">Analyzerオプションです。</param>
    /// <param name="propertyName">プロパティ名です。</param>
    /// <param name="defaultValue">既定値です。</param>
    /// <param name="cancellationToken">キャンセル制御です。</param>
    /// <returns>解析した正の整数値です。</returns>
    internal static int GetPositiveIntPropertyValue(
        AnalyzerOptions options,
        string propertyName,
        int defaultValue,
        CancellationToken cancellationToken)
    {
        string? project = GetLastPropertyValue(options, ".csproj", propertyName, cancellationToken);
        if (TryParsePositiveInt(project, out int projectLimit))
        {
            return projectLimit;
        }

        string? props = GetLastPropertyValue(options, ".props", propertyName, cancellationToken);
        return TryParsePositiveInt(props, out int propsLimit) ? propsLimit : defaultValue;
    }

    /// <summary>
    /// RAW301の許可NoWarn ID集合を取得します。
    /// </summary>
    /// <param name="options">Analyzerオプションです。</param>
    /// <param name="cancellationToken">キャンセル制御です。</param>
    /// <param name="defaultIds">既定許可IDです。</param>
    /// <returns>許可NoWarn ID集合です。</returns>
    public static HashSet<string> GetAllowedNoWarnIds(
        AnalyzerOptions options,
        IEnumerable<string> defaultIds,
        CancellationToken cancellationToken)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        if (defaultIds is null)
        {
            throw new ArgumentNullException(nameof(defaultIds));
        }

        HashSet<string> allowedIds = new(StringComparer.OrdinalIgnoreCase);
        foreach (string id in defaultIds)
        {
            AddNoWarnId(allowedIds, id);
        }

        foreach (string value in EnumeratePropertyValues(
            options,
            ".props",
            AnalyzerPropertyNames.Raw301AllowedNoWarnIds,
            cancellationToken))
        {
            AddNoWarnIdsFromProperty(allowedIds, value);
        }

        foreach (string value in EnumeratePropertyValues(
            options,
            ".csproj",
            AnalyzerPropertyNames.Raw301AllowedNoWarnIds,
            cancellationToken))
        {
            AddNoWarnIdsFromProperty(allowedIds, value);
        }

        return allowedIds;
    }

    /// <summary>
    /// 設定値文字列から許可IDを追加します。
    /// </summary>
    /// <param name="allowedIds">追加先集合です。</param>
    /// <param name="propertyValue">設定値文字列です。</param>
    private static void AddNoWarnIdsFromProperty(HashSet<string> allowedIds, string propertyValue)
    {
        foreach (string token in propertyValue.Split(';'))
        {
            AddNoWarnId(allowedIds, token);
        }
    }

    /// <summary>
    /// 許可IDを集合へ追加します。
    /// </summary>
    /// <param name="allowedIds">追加先集合です。</param>
    /// <param name="id">追加対象IDです。</param>
    private static void AddNoWarnId(HashSet<string> allowedIds, string id)
    {
        string normalized = id.Trim();
        if (normalized.Length == 0)
        {
            return;
        }

        if (normalized.StartsWith("$(", StringComparison.Ordinal))
        {
            return;
        }

        if (!DiagnosticIdPolicy.IsValidDiagnosticId(normalized))
        {
            return;
        }

        allowedIds.Add(normalized);
    }

    /// <summary>
    /// 対象拡張子の最後の設定値を取得します。
    /// </summary>
    /// <param name="options">Analyzerオプションです。</param>
    /// <param name="extension">対象拡張子です。</param>
    /// <param name="propertyName">プロパティ名です。</param>
    /// <param name="cancellationToken">キャンセル制御です。</param>
    /// <returns>最後に見つかった設定値です。未検出時は <see langword="null" /> を返します。</returns>
    private static string? GetLastPropertyValue(
        AnalyzerOptions options,
        string extension,
        string propertyName,
        CancellationToken cancellationToken)
    {
        return EnumeratePropertyValues(options, extension, propertyName, cancellationToken).LastOrDefault();
    }

    /// <summary>
    /// AdditionalFilesから指定プロパティ値を列挙します。
    /// </summary>
    /// <param name="options">Analyzerオプションです。</param>
    /// <param name="extension">対象拡張子です。</param>
    /// <param name="propertyName">プロパティ名です。</param>
    /// <param name="cancellationToken">キャンセル制御です。</param>
    /// <returns>抽出した設定値列です。</returns>
    private static IEnumerable<string> EnumeratePropertyValues(
        AnalyzerOptions options,
        string extension,
        string propertyName,
        CancellationToken cancellationToken)
    {
        foreach (AdditionalText additionalFile in options.AdditionalFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!additionalFile.Path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            SourceText? text = additionalFile.GetText(cancellationToken);
            if (text is null)
            {
                continue;
            }

            XDocument? document = ReadConfigurationDocument(text.ToString());
            if (document is null)
            {
                continue;
            }

            foreach (XElement element in document.Descendants())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!string.Equals(element.Name.LocalName, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string value = element.Value.Trim();
                if (value.Length == 0)
                {
                    continue;
                }

                yield return value;
            }
        }
    }

    /// <summary>
    /// コメントを除外して設定ファイルのXMLを読み込みます。
    /// </summary>
    /// <param name="content">設定ファイルの内容です。</param>
    /// <param name="options">診断位置を取得する場合は <see cref="LoadOptions.SetLineInfo" /> を指定します。</param>
    /// <returns>読み込んだ文書です。XMLが不正な場合は <see langword="null" /> を返します。</returns>
    public static XDocument? ReadConfigurationDocument(string content, LoadOptions options = LoadOptions.None)
    {
        XmlReaderSettings settings = new()
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
        };

        try
        {
            using StringReader contentReader = new(content);
            using XmlReader reader = XmlReader.Create(contentReader, settings);
            return XDocument.Load(reader, options);
        }
        catch (XmlException)
        {
            // 編集途中などでXMLが不正な場合は、このファイルの設定を使いません。
            return null;
        }
    }

    /// <summary>
    /// 正の整数を解析します。
    /// </summary>
    /// <param name="value">解析対象文字列です。</param>
    /// <param name="parsedValue">解析結果です。</param>
    /// <returns>解析成功時は <see langword="true" /> を返します。</returns>
    private static bool TryParsePositiveInt(string? value, out int parsedValue)
    {
        if (!int.TryParse(value, out parsedValue))
        {
            return false;
        }

        return parsedValue > 0;
    }
}
