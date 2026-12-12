using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 実際の変換と格納先の使い方から、回避できるボックス化の診断を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW177AvoidableBoxingAnalyzerTests
{
    /// <summary>
    /// 明示・暗黙の変換で、ボックス化される値だけを報告します。
    /// </summary>
    [Theory]
    [InlineData("object value = /*診断位置*/n;", "n")]
    [InlineData("object value = (object)/*診断位置*/n;", "n")]
    [InlineData("object value; value = /*診断位置*/n;", "n")]
    [InlineData("IComparable value = /*診断位置*/n;", "n")]
    [InlineData("Enum value = /*診断位置*/DayOfWeek.Friday;", "DayOfWeek.Friday")]
    [InlineData("ValueType value = /*診断位置*/new Point();", "new Point()")]
    [InlineData("object value = /*診断位置*/new int?(n);", "new int?(n)")]
    [InlineData("object value = /*診断位置*/n + 1; _ = value.ToString();", "n + 1")]
    [InlineData("var values = new List<object>(); foreach (int number in new[] { n }) values.Add(/*診断位置*/number);", "number")]
    [InlineData("var values = new List<object>(10); values.Insert(0, (object)/*診断位置*/n);", "n")]
    [InlineData("var values = new List<IComparable>(); values.Add(/*診断位置*/n);", "n")]
    [InlineData("var values = new List<object> { /*診断位置*/n }; _ = values.Count;", "n")]
    [InlineData("object[] values = new object[1]; values[0] = /*診断位置*/n;", "n")]
    [InlineData("object[] values = { /*診断位置*/n };", "n")]
    [InlineData("object[] values = [/*診断位置*/n];", "n")]
    [InlineData("List<object> values = []; values.Add(/*診断位置*/n);", "n")]
    [InlineData("List<object> values = new(); values.Add(/*診断位置*/n);", "n")]
    [InlineData("object[] values = new object[] { (object)/*診断位置*/n };", "n")]
    [InlineData("object value = /*診断位置*/(int?)n;", "(int?)n")]
    [InlineData("Send((object)/*診断位置*/n);", "n")]
    [InlineData("Send((object)(/*診断位置*/n + 1));", "n + 1")]
    public async Task RAW177_値型の式に一度だけ報告する(string body, string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        string source = DiagnosticLocationAssert.RemoveMarker(Wrap(body), out int start);
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);
        Diagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("パフォーマンス", diagnostic.Descriptor.Category);
        Assert.Contains("ボックス化", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW177", source, start, expression);
    }

    /// <summary>
    /// 変更できない契約や異なる型の混在、ボックス化でない変換を除外します。
    /// </summary>
    [Theory]
    [InlineData("object value = n; value = \"other\";")]
    [InlineData("object value = n; object copy = value;")]
    [InlineData("object value = n; Log(value);")]
    [InlineData("object value = n; _ = ReferenceEquals(value, value);")]
    [InlineData("object value = n; value = null;")]
    [InlineData("object value; Log(value = n);")]
    [InlineData("object value = n; System.Action action = () => Log(value);")]
    [InlineData("int? maybe = null; object value = (long?)maybe;")]
    [InlineData("object value = new object(); value = n;")]
    [InlineData("IComparable value = n; Log(value);")]
    [InlineData("var values = new List<object>(); values.Add(n); values.Add(1L);")]
    [InlineData("var values = new List<object>(); values.Add(\"text\"); values.Add(n);")]
    [InlineData("object[] values = { n, \"text\" };")]
    [InlineData("object[] values = new object[2]; values[0] = n; values[1] = DayOfWeek.Friday;")]
    [InlineData("var values = new List<object> { n }; Log(values);")]
    [InlineData("var values = new List<object>(); values.Add(n); var alias = values; alias.Add(\"x\");")]
    [InlineData("var values = new List<object>(external); values.Add(n);")]
    [InlineData("object[] values = new object[2]; values[0] = n; Log(values[0]);")]
    [InlineData("List<object> values = [n, \"x\"];")]
    [InlineData("var values = new List<int>(); values.Add(n);")]
    [InlineData("object value = (int?)null;")]
    [InlineData("int? maybe = n; object value = maybe;")]
    [InlineData("object value = default(int?);")]
    [InlineData("long value = n;")]
    [InlineData("object value = \"text\";")]
    [InlineData("string value = new Point();")]
    [InlineData("int value = (int)boxed;")]
    [InlineData("Send(n);")]
    [InlineData("Log(n); Log((object)n);")]
    [InlineData("for (int i=0; i<n; i++) Log(i);")]
    [InlineData("Log(new object[] { n });")]
    [InlineData("external.Add(n);")]
    [InlineData("object value = boxed;")]
    public async Task RAW177_格納先の変更が不適切な場合や通常の変換には報告しない(string body)
    {
        Assert.Empty(await AnalyzeAsync(Wrap(body)));
    }

    /// <summary>
    /// 同じ格納先で複数回の変換があれば各箇所に報告します。
    /// </summary>
    [Fact]
    public async Task RAW177_複数の書き込みを個別に検出する()
    {
        string source = Wrap("var numbers = new List<object> { 10 }; numbers.Add(20); numbers[0] = 30;");
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);
        Assert.Equal(3, diagnostics.Length);
        foreach (string number in new[] { "10", "20", "30" })
        {
            DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW177", source, source.IndexOf(number, StringComparison.Ordinal), number);
        }
    }

    /// <summary>
    /// 制約なしの型引数と値型制約、制約付きの呼び出しを区別します。
    /// </summary>
    [Theory]
    [InlineData("void Test<T>(T x) { object value = x; }", 0)]
    [InlineData("void Test<T>(T x) where T : class { object value = x; }", 0)]
    [InlineData("void Test<T>(T x) where T : struct { object value = x; }", 1)]
    [InlineData("int Test<T>(T x) where T : struct, System.IComparable<T> => x.CompareTo(x);", 0)]
    [InlineData("void Log<T>(T x) { } void Test(int n) { Log(n); }", 0)]
    [InlineData("void Log<T>(T x) { } void Log(object x) { } void Test(int n) { Log((object)n); }", 1)]
    [InlineData("int Log(int x) => x; void Log(object x) { } void Test(int n) { Log((object)n); }", 0)]
    [InlineData("void Log(int x, bool y) { } void Log(object x) { } void Test(int n) { Log((object)n); }", 0)]
    [InlineData("object Get(int n) => n;", 0)]
    public async Task RAW177_呼び出し先の引数と戻り値に従う(string method, int count)
    {
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync("class Target { " + method + " }");
        Assert.Equal(count, diagnostics.Length);
        Assert.All(diagnostics, static diagnostic => Assert.Equal("RAW177", diagnostic.Id));
    }

    /// <summary>
    /// Unityの固定APIは変更せず、自分で型を選べる格納先だけ報告します。
    /// </summary>
    [Theory]
    [InlineData("Unity")]
    [InlineData("Default")]
    public async Task RAW177_Unityの値型とオブジェクト参照を区別する(string architecture)
    {
        const string source = """
            using System.Collections.Generic;
            using UnityEngine;
            class Behaviour : MonoBehaviour
            {
                void Save(Vector3 position, GameObject target)
                {
                    var values = new List<object>();
                    values.Add(position);
                    var vectors = new List<Vector3>();
                    vectors.Add(position);
                    Debug.Log(position);
                    object reference = target;
                }
            }
            """;
        ImmutableArray<Diagnostic> diagnostics = await UnityTestCompilation.AnalyzeAsync(
            source, new AvoidableBoxingAnalyzer(), architecture);
        Assert.Single(diagnostics);
        int start = source.IndexOf("Add(position)", StringComparison.Ordinal) + 4;
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW177", source, start, "position");
    }

    /// <summary>
    /// 同名の型は固定APIとは限らないため、呼び出し先の解決結果を優先します。
    /// </summary>
    [Fact]
    public async Task RAW177_Debugと同名の型を一律に除外しない()
    {
        const string source = """
            static class Debug
            {
                public static void Log(object value) { }
                public static void Log(int value) { }
                public static void Test(int n) => Debug.Log((object)n);
            }
            """;
        Assert.Equal("RAW177", Assert.Single(await UnityTestCompilation.AnalyzeAsync(source, new AvoidableBoxingAnalyzer())).Id);
    }

    /// <summary>
    /// 生成コードやテストコードを対象から除外します。
    /// </summary>
    [Theory]
    [InlineData("/repo/src/Sample.g.cs", "App")]
    [InlineData("/repo/tests/Sample.cs", "App.Tests")]
    public async Task RAW177_適用範囲を区別する(string path, string assembly)
    {
        Assert.Empty(await AnalyzerTestHelper.AnalyzeAsync(
            Wrap("object value = n;"), new AvoidableBoxingAnalyzer(), path, assembly));
    }

    /// <summary>
    /// ボックス化の有無を判定するコードをコンパイルします。
    /// </summary>
    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source) =>
        LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new AvoidableBoxingAnalyzer());

    /// <summary>
    /// 固定API、オーバーロード、ユーザー定義変換を持つ検証用ソースを作成します。
    /// </summary>
    private static string Wrap(string body) => $$"""
        using System;
        using System.Collections.Generic;
        struct Point { public static implicit operator string(Point point) => ""; }
        class Target
        {
            void Log(object value) { }
            void Send(object value) { }
            void Send(int value) { }
            void Test(int n, List<object> external, object boxed) { {{body}} }
        }
        """;
}
