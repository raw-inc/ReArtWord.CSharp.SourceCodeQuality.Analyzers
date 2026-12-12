using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// Unityの型を別アセンブリで定義し、利用側のコンパイルにアナライザーを適用します。
/// </summary>
internal static class UnityTestCompilation
{
    private static readonly CSharpParseOptions ParseOptions = new(
        LanguageVersion.CSharp9, preprocessorSymbols: ["NETSTANDARD2_1", "UNITY_EDITOR"]);
    private static readonly CSharpCompilationOptions Options = new(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true);
    private static readonly MetadataReference Runtime = MetadataReference.CreateFromFile(typeof(object).Assembly.Location);
    private static readonly MetadataReference Engine = CreateEngine("UnityEngine.CoreModule");

    /// <summary>
    /// コンパイルに成功するソースを解析します。
    /// </summary>
    /// <param name="source">アプリケーションのソースです。</param>
    /// <param name="analyzer">検証対象のアナライザーです。</param>
    /// <param name="architecture">解析対象の指定です。未指定の場合は追加ファイルを渡しません。</param>
    /// <param name="useLookalike">同じ完全修飾名の型を定義した別のライブラリを参照するかどうかです。</param>
    /// <param name="version">利用先の言語バージョンです。</param>
    /// <returns>アナライザーの診断です。</returns>
    public static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(
        string source,
        DiagnosticAnalyzer analyzer,
        string? architecture = "Unity",
        bool useLookalike = false,
        LanguageVersion version = LanguageVersion.CSharp9)
    {
        CSharpCompilation compilation = CSharpCompilation.Create(
            "Game",
            [CSharpSyntaxTree.ParseText(source, ParseOptions.WithLanguageVersion(version), "/repo/Assets/Target.cs")],
            [Runtime, useLookalike ? CreateEngine("OtherLibrary") : Engine],
            Options);
        Assert.Empty(compilation.GetDiagnostics().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        Dictionary<string, string> files = new();
        if (architecture is not null)
        {
            files["/repo/Directory.Build.props"] =
                $"<Project><PropertyGroup><TargetArchitecture>{architecture}</TargetArchitecture></PropertyGroup></Project>";
        }

        AnalyzerOptions options = AnalyzerTestHelper.CreateAnalyzerOptions(files);
        return await compilation.WithAnalyzers([analyzer], options).GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// 検証に必要なUnityの型だけを定義した参照先を作成します。
    /// </summary>
    /// <param name="assemblyName">参照先のアセンブリ名です。</param>
    /// <returns>作成したメタデータ参照です。</returns>
    private static CompilationReference CreateEngine(string assemblyName)
    {
        const string source = """
            namespace UnityEngine
            {
                public class Object
                {
                    public static bool operator ==(Object a, Object b) => false;
                    public static bool operator !=(Object a, Object b) => true;
                }
                public class Component : Object { }
                public class MonoBehaviour : Component { }
                public class ScriptableObject : Object { }
                public class GameObject : Object { }
                public class Transform : Component { }
                public class Collider : Component { }
                public class Collision { }
                public struct Vector3 { }
                public static class Debug { public static void Log(object message) { } }
                public sealed class SerializeField : System.Attribute { }
                public sealed class SerializeReference : System.Attribute { }
                public sealed class DictionaryDisplayAttribute : System.Attribute { }
            }
            namespace Unity.Jobs
            {
                public interface IJob { void Execute(); }
            }
            """;
        CSharpCompilation compilation = CSharpCompilation.Create(
            assemblyName, [CSharpSyntaxTree.ParseText(source, ParseOptions)], [Runtime], Options);
        Assert.Empty(compilation.GetDiagnostics().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        return compilation.ToMetadataReference();
    }
}
