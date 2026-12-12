using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// Unityのシリアライズ対象と通常のコレクションを区別できることを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW170UnitySerializationTests
{
    /// <summary>
    /// シリアライズされるフィールドを除外し、同じ型の通常のフィールドは検査します。
    /// </summary>
    /// <param name="declaration">シリアライズされる型の宣言です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("public class Settings : BaseComponent")]
    [InlineData("public class Settings : ScriptableObject")]
    [InlineData("[Serializable] public class Settings")]
    [InlineData("[Serializable] public struct Settings")]
    public async Task RAW170_Unityが保存するフィールドだけを除外する(string declaration)
    {
        string source = DiagnosticLocationAssert.RemoveMarker($$"""
            using System;
            using System.Collections.Generic;
            using UnityEngine;
            using Save = UnityEngine.SerializeField;
            public class BaseComponent : MonoBehaviour { }
            public class Target : MonoBehaviour
            {
                public Settings settings;
                [Serializable] public class Data { }
                public interface IItem { }
                {{declaration}}
                {
                    [Save] private List<int> ids;
                    public GameObject[] targets;
                    public List<Data> values;
                    [SerializeReference] private List<IItem> entries;
                    [SerializeReference] private object[] references;
                    [SerializeField] private Dictionary<string, int> lookup;
                    private List<int> /*診断位置*/cache;
                }
            }
            """, out int start);

        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(source, new CollectionReadonlyAnalyzer());

        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(diagnostics).Severity);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW170", source, start, "cache");
    }

    /// <summary>
    /// 保存対象にならないフィールドや通常のプロパティには提案を残します。
    /// </summary>
    /// <param name="member">検査する宣言です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("[NonSerialized] public List<int> items;")]
    [InlineData("[NonSerialized, SerializeField] private List<int> items;")]
    [InlineData("[Other.SerializeField] private List<int> items;")]
    [InlineData("[Other.SerializeReference] private List<object> items;")]
    [InlineData("[SerializeField] private static List<int> items;")]
    [InlineData("public Dictionary<string, int> items;")]
    [InlineData("[SerializeField] private Dictionary<int, List<int>> items;")]
    [InlineData("public HashSet<int> items;")]
    [InlineData("public int[,] items;")]
    [InlineData("public int[][] items;")]
    [InlineData("public List<int[]> items;")]
    [InlineData("public List<List<int>> items;")]
    [InlineData("public List<Unmarked> items;")]
    [InlineData("public List<Guid> items;")]
    [InlineData("public List<object> items;")]
    [InlineData("public List<Large> items;")]
    [InlineData("[SerializeReference] private List<int> items;")]
    [InlineData("[SerializeReference] private GameObject[] items;")]
    [InlineData("public List<int> Items { get; set; }")]
    public async Task RAW170_Unityが保存しないコレクションを検出する(string member)
    {
        string source = $$"""
            using System;
            using System.Collections.Generic;
            using UnityEngine;
            namespace Other
            {
                public class SerializeField : Attribute { }
                public class SerializeReference : Attribute { }
            }
            public enum Large : long { One }
            public class Unmarked { }
            public class Target : MonoBehaviour { {{member}} }
            """;

        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(source, new CollectionReadonlyAnalyzer());

        Assert.Equal("RAW170", Assert.Single(diagnostics).Id);
    }

    /// <summary>
    /// 通常クラスや、解析対象の指定と参照がそろわない場合には除外しません。
    /// </summary>
    /// <param name="owner">宣言元の型です。</param>
    /// <param name="architecture">解析対象の設定です。</param>
    /// <param name="useLookalike">別のライブラリを参照するかどうかです。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("class Target", "Unity", false)]
    [InlineData("class Target : MonoBehaviour", "Default", false)]
    [InlineData("class Target : MonoBehaviour", null, false)]
    [InlineData("class Target : MonoBehaviour", "Unity", true)]
    public async Task RAW170_属性や型名だけで除外しない(string owner, string? architecture, bool useLookalike)
    {
        string source = $"using UnityEngine; {owner} {{ [SerializeField] private int[] ids; }}";

        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(
            source, new CollectionReadonlyAnalyzer(), architecture, useLookalike);

        Assert.Equal("RAW170", Assert.Single(diagnostics).Id);
    }
}
