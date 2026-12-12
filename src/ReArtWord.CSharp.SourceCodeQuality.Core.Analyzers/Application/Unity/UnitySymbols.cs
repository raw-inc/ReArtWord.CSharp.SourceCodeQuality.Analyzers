using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Configuration;
using ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Contracts.Configuration;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Application.Unity;

/// <summary>
/// 解析対象のコンパイルが参照するUnityの型を照合します。
/// </summary>
internal sealed class UnitySymbols
{
    private readonly Compilation compilation;
    private readonly INamedTypeSymbol? monoBehaviour;
    private readonly INamedTypeSymbol? scriptableObject;

    /// <summary>
    /// Unityの基底型を取得します。
    /// </summary>
    /// <param name="compilation">解析対象のコンパイルです。</param>
    /// <param name="objectType">UnityEngine.Objectのシンボルです。</param>
    private UnitySymbols(Compilation compilation, INamedTypeSymbol objectType)
    {
        this.compilation = compilation;
        ObjectType = objectType;
        monoBehaviour = GetEngineType("UnityEngine.MonoBehaviour");
        scriptableObject = GetEngineType("UnityEngine.ScriptableObject");
    }

    /// <summary>
    /// UnityEngine.Objectのシンボルを取得します。
    /// </summary>
    public INamedTypeSymbol ObjectType { get; }

    /// <summary>
    /// Unityが明示され、エンジン本体を参照している場合だけ型情報を取得します。
    /// </summary>
    /// <param name="compilation">解析対象のコンパイルです。</param>
    /// <param name="options">コンパイルのアナライザーオプションです。</param>
    /// <param name="cancellationToken">キャンセルトークンです。</param>
    /// <returns>Unity向けの判定を行わない場合は <see langword="null" /> を返します。</returns>
    public static UnitySymbols? TryCreate(Compilation compilation, AnalyzerOptions options, CancellationToken cancellationToken)
    {
        INamedTypeSymbol? objectType = compilation.GetTypeByMetadataName("UnityEngine.Object");
        if (objectType is null
            || objectType.ContainingAssembly.Name is not ("UnityEngine" or "UnityEngine.CoreModule")
            || SymbolEqualityComparer.Default.Equals(objectType.ContainingAssembly, compilation.Assembly)
            || AnalyzerConfigurationReader.GetTargetArchitecture(options, cancellationToken) != TargetArchitecture.Unity)
        {
            return null;
        }

        return new UnitySymbols(compilation, objectType);
    }

    /// <summary>
    /// エンジンの各モジュールから型を解決し、利用側が定義した同名の型と区別します。
    /// </summary>
    /// <param name="metadataName">型の完全修飾名です。</param>
    /// <returns>参照先に該当の型がなければ <see langword="null" /> を返します。</returns>
    public INamedTypeSymbol? GetEngineType(string metadataName)
    {
        INamedTypeSymbol? type = compilation.GetTypeByMetadataName(metadataName);
        if (type is null || SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly))
        {
            return null;
        }

        string assembly = type.ContainingAssembly.Name;
        return assembly.Equals("UnityEngine", StringComparison.Ordinal)
            || (assembly.StartsWith("UnityEngine.", StringComparison.Ordinal) && assembly.EndsWith("Module", StringComparison.Ordinal))
            ? type
            : null;
    }

    /// <summary>
    /// MonoBehaviourの派生型か判定します。
    /// </summary>
    /// <param name="type">判定対象の型です。</param>
    /// <returns>間接継承を含む派生型なら <see langword="true" /> を返します。</returns>
    public bool IsMonoBehaviour(ITypeSymbol type) => InheritsFrom(type, monoBehaviour);

    /// <summary>
    /// ScriptableObjectの派生型か判定します。
    /// </summary>
    /// <param name="type">判定対象の型です。</param>
    /// <returns>間接継承を含む派生型なら <see langword="true" /> を返します。</returns>
    public bool IsScriptableObject(ITypeSymbol type) => InheritsFrom(type, scriptableObject);

    /// <summary>
    /// Unityがオブジェクト参照として保存する型か判定します。
    /// </summary>
    /// <param name="type">判定対象の型です。</param>
    /// <returns>UnityEngine.Objectまたはその派生型なら <see langword="true" /> を返します。</returns>
    public bool IsUnityObject(ITypeSymbol type) => InheritsFrom(type, ObjectType);

    /// <summary>
    /// 基底型をたどって指定の型と照合します。
    /// </summary>
    /// <param name="type">判定対象の型です。</param>
    /// <param name="baseType">照合する基底型です。</param>
    /// <returns>一致する型があれば <see langword="true" /> を返します。</returns>
    private static bool InheritsFrom(ITypeSymbol type, INamedTypeSymbol? baseType)
    {
        if (baseType is null)
        {
            return false;
        }

        for (ITypeSymbol? current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, baseType))
            {
                return true;
            }
        }

        return false;
    }
}
