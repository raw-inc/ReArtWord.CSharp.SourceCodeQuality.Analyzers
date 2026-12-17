using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Configuration;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Configuration;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;

/// <summary>
/// メソッド呼び出しの診断と修正で、同じ設定と計測範囲を使います。
/// </summary>
internal sealed class InvocationLayout(AnalyzerOptions options, CancellationToken cancellationToken)
{
    private readonly int threshold = AnalyzerConfigurationReader.GetPositiveIntPropertyValue(
        options, AnalyzerPropertyNames.Raw468InvocationWrapThreshold, 64, cancellationToken);
    private readonly decimal fullWidth = AnalyzerConfigurationReader.GetFullWidthCharacterWidth(options, cancellationToken);

    /// <summary>
    /// 呼び出し元や後続のチェーンを除き、型引数を含むメソッド名から閉じ括弧までを調べます。
    /// </summary>
    internal SeparatedListLayout? Measure(InvocationExpressionSyntax call, SourceText text, CancellationToken token)
    {
        SimpleNameSyntax? name = call.Expression switch
        {
            IdentifierNameSyntax { Identifier.Text: "nameof" } => null,
            SimpleNameSyntax simple => simple,
            MemberAccessExpressionSyntax access => access.Name,
            MemberBindingExpressionSyntax binding => binding.Name,
            _ => null,
        };
        ArgumentListSyntax list = call.ArgumentList;
        if (name is null || text.Lines.GetLineFromPosition(name.SpanStart).End >= list.Span.End
            || name.ContainsDiagnostics || list.ContainsDiagnostics || list.ContainsDirectives)
        {
            return null;
        }

        return SeparatedListLayout.Measure(
            text, name.Span, list.OpenParenToken, list.Arguments, list.CloseParenToken, threshold, fullWidth, token);
    }
}
