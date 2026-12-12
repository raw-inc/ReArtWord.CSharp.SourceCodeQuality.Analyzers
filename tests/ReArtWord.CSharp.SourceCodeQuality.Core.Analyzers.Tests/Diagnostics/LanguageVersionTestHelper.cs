using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 言語バージョンと参照先を指定し、コンパイルできるコードの診断を取得します。
/// </summary>
internal static class LanguageVersionTestHelper
{
    /// <summary>
    /// 指定した言語バージョンでアナライザーを実行します。
    /// </summary>
    /// <param name="source">検査するソースです。</param>
    /// <param name="version">言語バージョンです。</param>
    /// <param name="analyzer">検査するアナライザーです。</param>
    /// <param name="referenceSource">標準の参照先の代わりに使う型定義です。</param>
    /// <returns>アナライザーの診断です。</returns>
    public static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(
        string source,
        LanguageVersion version,
        DiagnosticAnalyzer analyzer,
        string? referenceSource = null)
    {
        CSharpParseOptions parseOptions = new(version);
        CSharpCompilationOptions options = new(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true);
        MetadataReference reference;
        if (referenceSource is null)
        {
            reference = MetadataReference.CreateFromFile(typeof(object).Assembly.Location);
        }
        else
        {
            CSharpCompilation library = CSharpCompilation.Create(
                "Reference",
                [CSharpSyntaxTree.ParseText(referenceSource, parseOptions)],
                options: options);
            Assert.Empty(library.GetDiagnostics().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
            reference = library.ToMetadataReference();
        }

        CSharpCompilation compilation = CSharpCompilation.Create(
            "Application",
            [CSharpSyntaxTree.ParseText(source, parseOptions, "/repo/src/Target.cs")],
            [reference],
            options);
        Assert.Empty(compilation.GetDiagnostics().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        return compilation.WithAnalyzers([analyzer]).GetAnalyzerDiagnosticsAsync();
    }
}
