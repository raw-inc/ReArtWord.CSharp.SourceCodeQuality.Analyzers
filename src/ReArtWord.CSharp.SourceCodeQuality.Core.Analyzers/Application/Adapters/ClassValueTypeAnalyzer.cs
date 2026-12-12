using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.ValueTypes;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers;

/// <summary>
/// 小さく不変で、参照の共有が不要なクラスに読み取り専用の構造体を提案します。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ClassValueTypeAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// サポートする診断定義を取得します。
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(DiagnosticCatalog.ClassValueTypeRule);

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
            if (start.Compilation is CSharpCompilation { LanguageVersion: >= LanguageVersion.CSharp7_2 })
            {
                ValueTypeCandidateAnalysis.Register(start, DiagnosticCatalog.ClassValueTypeRule, records: false);
            }
        });
    }
}
