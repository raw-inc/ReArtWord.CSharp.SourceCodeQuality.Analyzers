using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Configuration;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Configuration;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;

/// <summary>
/// メソッド宣言の診断と修正で、同じ設定と計測範囲を使います。
/// </summary>
internal sealed class DeclarationLayout(AnalyzerOptions options, CancellationToken cancellationToken)
{
    private readonly int threshold = AnalyzerConfigurationReader.GetPositiveIntPropertyValue(
        options, AnalyzerPropertyNames.Raw469DeclarationWrapThreshold, 128, cancellationToken);
    private readonly decimal fullWidth = AnalyzerConfigurationReader.GetFullWidthCharacterWidth(options, cancellationToken);

    /// <summary>
    /// 戻り値型や制約句を除き、型パラメーターを含むメソッド名から閉じ括弧までを調べます。
    /// </summary>
    internal SeparatedListLayout? Measure(MethodDeclarationSyntax method, SourceText text, CancellationToken token)
    {
        ParameterListSyntax list = method.ParameterList;
        int start = method.Identifier.SpanStart;
        if (text.Lines.GetLineFromPosition(start).End >= list.Span.End || method.Identifier.IsMissing
            || method.TypeParameterList?.ContainsDiagnostics == true || list.ContainsDiagnostics || list.ContainsDirectives)
        {
            return null;
        }

        TextSpan name = TextSpan.FromBounds(start, method.TypeParameterList?.Span.End ?? method.Identifier.Span.End);
        return SeparatedListLayout.Measure(
            text, name, list.OpenParenToken, list.Parameters, list.CloseParenToken, threshold, fullWidth, token);
    }
}
