using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 分岐の終了経路、比較対象の変化、RAW450との併用を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW465ExclusiveIfFlowTests
{
    /// <summary>
    /// 本体のすべての経路が後続の判定を抜ける場合は連続数をリセットします。
    /// </summary>
    [Theory]
    [InlineData("return;")]
    [InlineData("Run(); return;")]
    [InlineData("throw new System.Exception();")]
    [InlineData("if (skip) { return; } else { throw new System.Exception(); }")]
    [InlineData("break;")]
    [InlineData("continue;")]
    [InlineData("if (skip) { continue; } else { break; }")]
    public async Task RAW465_ガード節を挟んだ前後の二連続は許可する(string guard)
    {
        string source = $$"""
            class Target
            {
                void Run() { }
                void Test(int n, bool skip)
                {
                    for (int i = 0; i < 10; i++)
                    {
                        if (n == 1) { Run(); }
                        if (n == 2) { Run(); }
                        if (n == 3) { {{guard}} }
                        if (n == 4) { Run(); }
                        if (n == 5) { Run(); }
                    }
                }
            }
            """;
        Assert.Empty(await AnalyzeAsync(source));
    }

    /// <summary>
    /// 分岐の一部だけの終了や、別の関数内のreturnは外側の終了とはみなしません。
    /// </summary>
    [Theory]
    [InlineData("if (skip) { return; }")]
    [InlineData("if (skip) { throw new System.Exception(); }")]
    [InlineData("System.Action action = () => { return; }; action();")]
    [InlineData("System.Func<int> get = () => { return n; }; _ = get();")]
    [InlineData("void Local() { return; } Local();")]
    [InlineData("while (skip) { break; }")]
    [InlineData("switch (other) { case 1: break; }")]
    [InlineData("other++;")]
    [InlineData("Update(ref other);")]
    public async Task RAW465_後続に進める場合は数える(string body)
    {
        Diagnostic diagnostic = Assert.Single(await AnalyzeAsync(Wrap(body)));
        Assert.Equal("RAW465", diagnostic.Id);
        Assert.Contains("3個", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    /// <summary>
    /// 戻り値を伴う終了や列挙の終了と、再開する列挙を区別します。
    /// </summary>
    [Theory]
    [InlineData("int", "return 0;", "return 1;", 0)]
    [InlineData("System.Collections.Generic.IEnumerable<int>", "yield break;", "yield return 1;", 0)]
    [InlineData("System.Collections.Generic.IEnumerable<int>", "yield return 0;", "yield break;", 1)]
    public async Task RAW465_値を返す分岐の終了を区別する(string returnType, string body, string last, int count)
    {
        string source = $$"""
            class Target
            {
                {{returnType}} Test(int n)
                {
                    if (n == 1) { _ = n; }
                    if (n == 2) { {{body}} }
                    if (n == 3) { _ = n; }
                    {{last}}
                }
            }
            """;
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);
        Assert.Equal(count, diagnostics.Length);
        Assert.All(diagnostics, static diagnostic => Assert.Equal("RAW465", diagnostic.Id));
    }

    /// <summary>
    /// switchで判定を一度にすると結果が変わる場合は報告しません。
    /// </summary>
    [Theory]
    [InlineData("n = 3;")]
    [InlineData("n++;")]
    [InlineData("n += 1;")]
    [InlineData("(n, other) = (other, n);")]
    [InlineData("Update(ref n);")]
    [InlineData("Set(out n);")]
    [InlineData("if (skip) { n = 3; }")]
    [InlineData("ref int alias = ref n; alias++;")]
    [InlineData("System.Action action = () => n++; action();")]
    [InlineData("void Local() { n++; } Local();")]
    public async Task RAW465_判定対象を途中で変更する場合は除外する(string body)
    {
        Assert.Empty(await AnalyzeAsync(Wrap(body)));
    }

    /// <summary>
    /// 比較対象の書き換えが区間外の宣言や別名に隠れていても変更を要求しません。
    /// </summary>
    [Theory]
    [InlineData("int n", "System.Action change = () => n++;", "change();")]
    [InlineData("int n", "void Change() { n++; }", "Change();")]
    [InlineData("int n", "ref int alias = ref n;", "alias++;")]
    [InlineData("int n", "ref int alias = ref n;", "alias = 3;")]
    [InlineData("int n", "ref int alias = ref n;", "Update(ref alias);")]
    [InlineData("int n", "var values = System.Runtime.InteropServices.MemoryMarshal.CreateSpan(ref n, 1);", "values[0] = 3;")]
    [InlineData("ref int n", "", "Run();")]
    [InlineData("in int n", "", "Run();")]
    [InlineData("int value", "ref int n = ref value;", "Run();")]
    public async Task RAW465_キャプチャや参照経由で更新できる場合は報告しない(string parameter, string prefix, string body)
    {
        Assert.Empty(await AnalyzeAsync(Wrap(body, prefix, parameter)));
    }

    /// <summary>
    /// 別の変数につけた参照は分岐に影響しません。
    /// </summary>
    [Fact]
    public async Task RAW465_他の変数への参照で判定を変えない()
    {
        string source = Wrap("alias++;", "ref int alias = ref other;");
        Assert.Equal("RAW465", Assert.Single(await AnalyzeAsync(source)).Id);
    }

    /// <summary>
    /// フィールドやプロパティ、呼び出しの再評価、独自の演算子を伴う比較を除外します。
    /// </summary>
    [Theory]
    [InlineData("field")]
    [InlineData("Property")]
    [InlineData("GetValue()")]
    [InlineData("values[0]")]
    [InlineData("custom")]
    [InlineData("floating")]
    public async Task RAW465_値を直接保持しない式や独自の比較には報告しない(string expression)
    {
        string source = $$"""
            class Target
            {
                int field;
                int Property => field++;
                int GetValue() => field++;
                public static bool operator ==(Target left, int right) => true;
                public static bool operator !=(Target left, int right) => false;
                void Test(Target custom, int[] values, double floating)
                {
                    if ({{expression}} == 1) { _ = field; }
                    if ({{expression}} == 2) { _ = field; }
                    if ({{expression}} == 3) { _ = field; }
                }
            }
            """;
        Assert.Empty(await AnalyzeAsync(source));
    }

    /// <summary>
    /// 途中のbreakが新しいswitchに取り込まれるとループを終了できなくなります。
    /// </summary>
    [Fact]
    public async Task RAW465_外側へのbreakの飛び先を維持する()
    {
        const string source = """
            class Target
            {
                void Test(int n, bool stop)
                {
                    while (stop)
                    {
                        if (n == 1) { _ = n; }
                        if (n == 2) { if (stop) break; }
                        if (n == 3) { _ = n; }
                    }
                }
            }
            """;
        Assert.Empty(await AnalyzeAsync(source));
    }

    /// <summary>
    /// else if連鎖の個数には先頭のifを含めず、各規則を別々に無効化できます。
    /// </summary>
    [Theory]
    [InlineData(null, "RAW450,RAW465")]
    [InlineData("RAW450", "RAW465")]
    [InlineData("RAW465", "RAW450")]
    public async Task RAW465_RAW450の閾値と個別設定を維持する(string? disabled, string expected)
    {
        const string source = """
            class Target
            {
                void Run() { }
                void Test(int n)
                {
                    if (n == 0) { Run(); }
                    else if (n == 1) { Run(); }
                    else if (n == 2) { Run(); }

                    if (n == 3) { Run(); }
                    else if (n == 4) { Run(); }
                    else if (n == 5) { Run(); }
                    else if (n == 6) { Run(); }

                    if (n == 7) { Run(); }
                    if (n == 8) { Run(); }
                    if (n == 9) { Run(); }
                }
            }
            """;
        CSharpCompilationOptions options = new(OutputKind.DynamicallyLinkedLibrary);
        if (disabled is not null)
        {
            options = options.WithSpecificDiagnosticOptions(
                ImmutableDictionary<string, ReportDiagnostic>.Empty.Add(disabled, ReportDiagnostic.Suppress));
        }

        CSharpCompilation compilation = CSharpCompilation.Create(
            "App", [CSharpSyntaxTree.ParseText(source)], [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)], options);
        Assert.Empty(compilation.GetDiagnostics().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));
        ImmutableArray<Diagnostic> diagnostics = await compilation.WithAnalyzers(
            [new ControlFlowStyleAnalyzer(), new ExclusiveIfSequenceAnalyzer()]).GetAnalyzerDiagnosticsAsync();

        Assert.Equal(expected, string.Join(",", diagnostics.Select(static d => d.Id).Order()));
        foreach (Diagnostic diagnostic in diagnostics)
        {
            string first = diagnostic.Id == "RAW450" ? "if (n == 3)" : "if (n == 7)";
            Assert.Equal(source.IndexOf(first, StringComparison.Ordinal), diagnostic.Location.SourceSpan.Start);
        }
    }

    /// <summary>
    /// 解析対象をコンパイルして診断を取得します。
    /// </summary>
    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source) =>
        LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new ExclusiveIfSequenceAnalyzer());

    /// <summary>
    /// 中央の分岐だけを書き換えて、後続の条件に影響するか検証するためのソースです。
    /// </summary>
    private static string Wrap(string body, string prefix = "", string parameter = "int n") => $$"""
        class Target
        {
            void Run() { }
            void Update(ref int value) => value++;
            void Set(out int value) => value = 3;
            void Test({{parameter}}, int other, bool skip)
            {
                {{prefix}}
                if (n == 1) { Run(); }
                if (n == 2) { {{body}} }
                if (n == 3) { Run(); }
            }
        }
        """;
}
