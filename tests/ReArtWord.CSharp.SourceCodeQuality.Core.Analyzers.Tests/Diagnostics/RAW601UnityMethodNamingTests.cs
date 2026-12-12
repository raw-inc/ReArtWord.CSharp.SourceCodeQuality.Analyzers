using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// Unityから呼ばれるメソッドと、改名できない実装契約を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW601UnityMethodNamingTests
{
    /// <summary>
    /// Unityメッセージを除外し、同じ型の通常メソッドは検査します。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW601_RAW610_RAW611_Unityメッセージだけを除外する()
    {
        string source = DiagnosticLocationAssert.RemoveMarker("""
            using System.Threading.Tasks;
            using UnityEngine;
            public class ComponentBase : MonoBehaviour { }
            public class Target : ComponentBase
            {
                private async void Start() { await Task.Yield(); }
                private unsafe void Update() { }
                private async void Awake() { unsafe { } await Task.Yield(); }
                private unsafe void OnApplicationFocus(bool focus) { }
                private unsafe void OnTriggerEnter(Collider other) { }
                private unsafe void OnCollisionEnter(Collision collision) { }
                private unsafe void OnAudioFilterRead(float[] data, int channels) { }
                private async void /*診断位置*/Refresh() { await Task.Yield(); }
            }
            public class Settings : ScriptableObject
            {
                private unsafe void OnEnable() { }
                private async void OnDisable() { await Task.Yield(); }
            }
            """, out int start);

        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(source, new MethodNamingSuffixAnalyzer());

        Assert.Equal(DiagnosticSeverity.Error, Assert.Single(diagnostics).Severity);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW601", source, start, "Refresh");
    }

    /// <summary>
    /// 型やシグネチャが一致しないメソッドは名前だけで除外しません。
    /// </summary>
    /// <param name="baseType">継承元の型です。</param>
    /// <param name="method">検査するメソッドです。</param>
    /// <param name="expected">期待する診断IDです。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("object", "async void Start() { await Task.Yield(); }", "RAW601")]
    [InlineData("Other.MonoBehaviour", "unsafe void Update() { }", "RAW610")]
    [InlineData("ScriptableObject", "unsafe void Update() { }", "RAW610")]
    [InlineData("MonoBehaviour", "async Task Start() { await Task.Yield(); }", "RAW601")]
    [InlineData("MonoBehaviour", "async void Awake(int count) { unsafe { } await Task.Yield(); }", "RAW611")]
    [InlineData("MonoBehaviour", "static unsafe void Update() { }", "RAW610")]
    [InlineData("MonoBehaviour", "unsafe void Start<T>() { }", "RAW610")]
    [InlineData("MonoBehaviour", "unsafe void OnApplicationFocus(int focus) { }", "RAW610")]
    [InlineData("MonoBehaviour", "unsafe void OnTriggerEnter(Other.Collider other) { }", "RAW610")]
    [InlineData("MonoBehaviour", "unsafe void OnTriggerEnter(ref Collider other) { }", "RAW610")]
    [InlineData("MonoBehaviour", "unsafe void OnSomething() { }", "RAW610")]
    public async Task RAW601_RAW610_RAW611_通常のメソッドを検出する(string baseType, string method, string expected)
    {
        string source = $$"""
            using System.Threading.Tasks;
            using UnityEngine;
            namespace Other { class MonoBehaviour { } class Collider { } }
            class Target : {{baseType}} { {{method}} }
            """;

        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(source, new MethodNamingSuffixAnalyzer());

        Assert.Equal(expected, Assert.Single(diagnostics).Id);
    }

    /// <summary>
    /// Unity指定とUnityの参照がそろわなければ通常の検査を行います。
    /// </summary>
    /// <param name="architecture">解析対象の設定です。</param>
    /// <param name="useLookalike">別のライブラリを参照するかどうかです。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData(null, false)]
    [InlineData("Default", false)]
    [InlineData("Unity", true)]
    public async Task RAW610_設定や参照が異なる場合は除外しない(string? architecture, bool useLookalike)
    {
        const string source = "class Target : UnityEngine.MonoBehaviour { unsafe void Update() { } }";

        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(
            source, new MethodNamingSuffixAnalyzer(), architecture, useLookalike);

        Assert.Equal("RAW610", Assert.Single(diagnostics).Id);
    }

    /// <summary>
    /// インターフェース実装とoverrideを除外し、同名のオーバーロードと区別します。
    /// </summary>
    /// <param name="architecture">解析対象の設定です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("Unity")]
    [InlineData("Default")]
    public async Task RAW601_RAW610_RAW611_改名できない実装だけを除外する(string architecture)
    {
        string source = DiagnosticLocationAssert.RemoveMarker("""
            using System.Threading.Tasks;
            interface IWorker<T> { Task Run(T value); }
            interface IChild : IWorker<int> { }
            abstract class Worker { public abstract Task Read(); }
            class Target : Worker, IChild, Unity.Jobs.IJob
            {
                public unsafe void Execute() { }
                public unsafe void /*診断位置*/Execute(int value) { }
                public async Task Run(int value) { await Task.Yield(); }
                public override async Task Read() { unsafe { } await Task.Yield(); }
            }
            struct Job : Unity.Jobs.IJob
            {
                unsafe void Unity.Jobs.IJob.Execute() { }
            }
            """, out int start);

        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(
            source, new MethodNamingSuffixAnalyzer(), architecture);

        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(diagnostics).Severity);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW610", source, start, "Execute");
    }
}
