using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Configuration;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Filtering;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// 抑制運用ポリシー（NoWarn禁止とSuppressMessage統制）を検証するAnalyzerです。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SuppressionGovernanceAnalyzer : DiagnosticAnalyzer
{
    private static readonly string[] DefaultAllowedNoWarnCodes =
    [
        "CS1591",
        "CA1707",
    ];

    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(
            DiagnosticCatalog.NoWarnGovernanceRule,
            DiagnosticCatalog.SuppressJustificationRule,
            DiagnosticCatalog.SuppressReasonCommentRule);

    /// <summary>
    /// Analyzer初期化処理です。
    /// </summary>
    /// <param name="context">解析コンテキストです。</param>
    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationAction(AnalyzeNoWarnGovernance);
        context.RegisterSyntaxNodeAction(AnalyzeSuppressMessageAttribute, SyntaxKind.Attribute);
    }

    /// <summary>
    /// AdditionalFiles内のNoWarn運用を検証します。
    /// </summary>
    /// <param name="context">コンパイル解析コンテキストです。</param>
    private static void AnalyzeNoWarnGovernance(CompilationAnalysisContext context)
    {
        HashSet<string> allowedNoWarnCodes = AnalyzerConfigurationReader.GetAllowedNoWarnIds(
            context.Options,
            DefaultAllowedNoWarnCodes,
            context.CancellationToken);

        foreach (AdditionalText additionalFile in context.Options.AdditionalFiles)
        {
            if (!IsMetadataConfigurationFile(additionalFile.Path))
            {
                continue;
            }

            SourceText? sourceText = additionalFile.GetText(context.CancellationToken);
            if (sourceText is null)
            {
                continue;
            }

            foreach ((string id, TextSpan span) in NoWarnDiagnosticIds.Read(sourceText, context.CancellationToken))
            {
                if (allowedNoWarnCodes.Contains(id))
                {
                    continue;
                }

                Location location = Location.Create(additionalFile.Path, span, sourceText.Lines.GetLinePositionSpan(span));
                Diagnostic diagnostic = Diagnostic.Create(
                    DiagnosticCatalog.NoWarnGovernanceRule,
                    location,
                    id);

                context.ReportDiagnostic(diagnostic);
            }
        }
    }

    /// <summary>
    /// SuppressMessage属性の利用形態を検証します。
    /// </summary>
    /// <param name="context">構文ノード解析コンテキストです。</param>
    private static void AnalyzeSuppressMessageAttribute(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is not AttributeSyntax attribute)
        {
            return;
        }

        if (!ProductionCodeFilter.IsProductionCode(attribute.SyntaxTree, context.SemanticModel.Compilation))
        {
            return;
        }

        if (!IsSuppressMessageAttribute(attribute, context.SemanticModel, context.CancellationToken))
        {
            return;
        }

        if (!HasReasonComment(attribute))
        {
            context.ReportDiagnostic(
                Diagnostic.Create(
                    DiagnosticCatalog.SuppressReasonCommentRule,
                    GetAttributeNameLocation(attribute)));
        }

        if (!HasValidJustification(attribute, out Location justificationLocation))
        {
            context.ReportDiagnostic(
                Diagnostic.Create(
                    DiagnosticCatalog.SuppressJustificationRule,
                    justificationLocation));
        }
    }

    /// <summary>
    /// 対象ファイルがプロジェクト設定ファイルか判定します。
    /// </summary>
    /// <param name="path">対象ファイルパスです。</param>
    /// <returns>対象ファイルの場合は <see langword="true" /> を返します。</returns>
    private static bool IsMetadataConfigurationFile(string path)
    {
        return path.EndsWith(".props", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".targets", StringComparison.OrdinalIgnoreCase)
            || path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 属性がSuppressMessageかどうか判定します。
    /// </summary>
    /// <param name="attribute">属性構文です。</param>
    /// <param name="semanticModel">セマンティックモデルです。</param>
    /// <param name="cancellationToken">キャンセル制御です。</param>
    /// <returns>SuppressMessage属性の場合は <see langword="true" /> を返します。</returns>
    private static bool IsSuppressMessageAttribute(AttributeSyntax attribute, SemanticModel semanticModel, CancellationToken cancellationToken)
    {
        SymbolInfo symbolInfo = semanticModel.GetSymbolInfo(attribute, cancellationToken);
        if (symbolInfo.Symbol is IMethodSymbol constructorSymbol)
        {
            return constructorSymbol.ContainingType.ToDisplayString().Equals(
                "System.Diagnostics.CodeAnalysis.SuppressMessageAttribute",
                StringComparison.Ordinal);
        }

        return attribute.Name.ToString().EndsWith("SuppressMessage", StringComparison.Ordinal)
            || attribute.Name.ToString().EndsWith("SuppressMessageAttribute", StringComparison.Ordinal);
    }

    /// <summary>
    /// 属性直前に抑制理由コメントがあるか判定します。
    /// </summary>
    /// <param name="attribute">属性構文です。</param>
    /// <returns>抑制理由コメントがある場合は <see langword="true" /> を返します。</returns>
    private static bool HasReasonComment(AttributeSyntax attribute)
    {
        if (attribute.Parent is not AttributeListSyntax attributeList)
        {
            return false;
        }

        return attributeList.GetLeadingTrivia().Any(trivia =>
            (trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia))
            && trivia.ToString().Contains("抑制理由", StringComparison.Ordinal));
    }

    /// <summary>
    /// SuppressMessageのJustification引数が有効か判定します。
    /// </summary>
    /// <param name="attribute">属性構文です。</param>
    /// <param name="diagnosticLocation">診断位置です。</param>
    /// <returns>有効なJustificationがある場合は <see langword="true" /> を返します。</returns>
    private static bool HasValidJustification(AttributeSyntax attribute, out Location diagnosticLocation)
    {
        diagnosticLocation = GetAttributeNameLocation(attribute);
        if (attribute.ArgumentList is null)
        {
            return false;
        }

        foreach (AttributeArgumentSyntax argument in attribute.ArgumentList.Arguments)
        {
            if (!IsJustificationArgument(argument))
            {
                continue;
            }

            diagnosticLocation = argument.GetLocation();
            if (argument.Expression is not LiteralExpressionSyntax literal
                || !literal.IsKind(SyntaxKind.StringLiteralExpression))
            {
                return false;
            }

            string value = literal.Token.ValueText;
            return !string.IsNullOrWhiteSpace(value);
        }

        return false;
    }

    /// <summary>
    /// 属性名の診断位置を取得します。
    /// </summary>
    /// <param name="attribute">属性構文です。</param>
    /// <returns>診断位置です。</returns>
    private static Location GetAttributeNameLocation(AttributeSyntax attribute)
    {
        return attribute.Name.GetLocation();
    }

    /// <summary>
    /// Justification引数か判定します。
    /// </summary>
    /// <param name="argument">属性引数です。</param>
    /// <returns>Justification引数の場合は <see langword="true" /> を返します。</returns>
    private static bool IsJustificationArgument(AttributeArgumentSyntax argument)
    {
        return argument.NameEquals?.Name.Identifier.Text.Equals("Justification", StringComparison.Ordinal) == true;
    }
}
