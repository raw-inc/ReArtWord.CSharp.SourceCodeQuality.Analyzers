using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Formatting;

/// <summary>
/// メソッド本体の開き波括弧を仮引数リストに続けるか、診断と各修正で共通に判定します。
/// </summary>
internal static class MethodBraceLayout
{
    /// <summary>
    /// 仮引数リストと開き波括弧を連結する診断を識別するプロパティです。
    /// </summary>
    internal const string JoinProperty = "JoinMethodBrace";

    /// <summary>
    /// 仮引数リストの両端が別の行にあり、直後に本体が続く場合に限り、間の空白を削除します。
    /// </summary>
    internal static BracePlacement GetPlacement(SyntaxToken brace, SourceText text, out TextSpan gap, bool? wrappedAfterEdit = null)
    {
        gap = default;
        if (!brace.IsKind(SyntaxKind.OpenBraceToken) || brace.IsMissing)
        {
            return BracePlacement.Preserve;
        }

        if (brace.Parent is not BlockSyntax { Parent: MethodDeclarationSyntax method })
        {
            return NewLineIfNeeded(brace, text);
        }

        if (method.ContainsDiagnostics && method.GetDiagnostics().Any(static d => d.Severity == DiagnosticSeverity.Error))
        {
            return BracePlacement.Preserve;
        }

        ParameterListSyntax parameters = method.ParameterList;
        SyntaxToken close = parameters.CloseParenToken;
        // 仮引数も同時に修正する場合は、修正後に折り返しが残るかで判定します。
        bool wrapped = wrappedAfterEdit ?? !text.Lines.GetLineFromPosition(parameters.OpenParenToken.SpanStart).Span.Contains(close.Span);
        if (!wrapped || close.GetNextToken(includeZeroWidth: true) != brace)
        {
            return NewLineIfNeeded(brace, text);
        }

        gap = TextSpan.FromBounds(close.Span.End, brace.SpanStart);
        for (int position = gap.Start; position < gap.End; position++)
        {
            if (!char.IsWhiteSpace(text[position]))
            {
                return BracePlacement.Preserve;
            }
        }

        return gap.IsEmpty ? BracePlacement.Preserve : BracePlacement.Join;
    }

    /// <summary>
    /// 行頭から開き波括弧までに空白しかなければ、すでに改行されているので移動しません。
    /// </summary>
    private static BracePlacement NewLineIfNeeded(SyntaxToken brace, SourceText text)
    {
        TextLine line = text.Lines.GetLineFromPosition(brace.SpanStart);
        for (int position = line.Start; position < brace.SpanStart; position++)
        {
            if (!char.IsWhiteSpace(text[position]))
            {
                return BracePlacement.NewLine;
            }
        }

        return BracePlacement.Preserve;
    }
}

/// <summary>
/// 開き波括弧の配置方法です。
/// </summary>
internal enum BracePlacement
{
    /// <summary>
    /// 次の行に配置します。
    /// </summary>
    NewLine,

    /// <summary>
    /// 閉じ丸括弧との間の空白を削除します。
    /// </summary>
    Join,

    /// <summary>
    /// 配置が正しいか、安全に移動できないため変更しません。
    /// </summary>
    Preserve,
}
