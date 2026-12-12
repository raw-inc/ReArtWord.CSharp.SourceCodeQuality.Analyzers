using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.ValueTypes;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// 小さく不変なレコードクラスに読み取り専用のレコード構造体を提案します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RecordValueTypeAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticCatalog.RecordValueTypeRule);

    /// <summary>
    /// 提案する構文を使用できるコンパイルでのみ検査します。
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
        context.RegisterCompilationStartAction(static start =>
        {
            if (start.Compilation is CSharpCompilation { LanguageVersion: >= LanguageVersion.CSharp10 }
                && start.Compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.IsExternalInit") is { } marker
                && start.Compilation.IsSymbolAccessibleWithin(marker, start.Compilation.Assembly))
            {
                ValueTypeCandidateAnalysis.Register(start, DiagnosticCatalog.RecordValueTypeRule, records: true);
            }
        });
    }
}
