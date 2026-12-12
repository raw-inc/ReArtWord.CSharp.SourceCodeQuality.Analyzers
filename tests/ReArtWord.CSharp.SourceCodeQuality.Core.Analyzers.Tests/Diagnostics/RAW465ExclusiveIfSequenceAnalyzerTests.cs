using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 同じ変数に対する排他的なif文の検出位置、連続数と案内内容を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW465ExclusiveIfSequenceAnalyzerTests
{
    private const string Three = "if (n == 1) { A(); } if (n == 2) { B(); } if (n == 3) { C(); }";

    /// <summary>
    /// 左右の入れ替え、構文、整数の幅にかかわらず、先頭のifに1件だけ報告します。
    /// </summary>
    [Theory]
    [InlineData("/*診断位置*/" + Three, 3)]
    [InlineData("/*診断位置*/" + Three + " if (n == 4) { A(); } if (n == 5) { B(); }", 5)]
    [InlineData("int k = n; /*診断位置*/if ((k) == 1L) A(); if (2 == k) B(); if (k is (3)) C();", 3)]
    [InlineData("const int a = 1; /*診断位置*/if (n is a) A(); if (n == 1 + 1) B(); if ((3 == n)) C();", 3)]
    [InlineData("/*診断位置*/if (s == State.A) A(); if (State.B == s) B(); if (s is State.C) C();", 3)]
    [InlineData("byte k = 1; /*診断位置*/if (k == 0) A(); if (k is 1) B(); if (255 == k) C();", 3)]
    [InlineData("ulong k = 1; /*診断位置*/if (k == 0) A(); if (k is 1) B(); if (k == ulong.MaxValue) C();", 3)]
    [InlineData("/*診断位置*/if (n == -1) A(); /* 空行 */\n\n if (n is 0) B(); // 次の判定\n if (1 == n) C();", 3)]
    [InlineData("if (b) A(); /*診断位置*/" + Three + " if (!b) C();", 3)]
    [InlineData("if (other == 0) A(); /*診断位置*/" + Three + " if (other == 4) C();", 3)]
    [InlineData("switch (other) { case 1: /*診断位置*/" + Three + " break; }", 3)]
    [InlineData("if (b) { /*診断位置*/" + Three + " }", 3)]
    public async Task RAW465_まとまりの先頭に連続数を報告する(string body, int count)
    {
        string source = DiagnosticLocationAssert.RemoveMarker(Wrap(body), out int start);
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);

        Diagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("可読性", diagnostic.Descriptor.Category);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW465", source, start, "if");
        string message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains($"{count}個", message, StringComparison.Ordinal);
        Assert.Contains("switch 文", message, StringComparison.Ordinal);
        Assert.DoesNotContain("switch 式", message, StringComparison.Ordinal);
    }

    /// <summary>
    /// 重複する比較、別の対象、別階層、else付きのifは合算しません。
    /// </summary>
    [Theory]
    [InlineData("if (n == 1) A(); if (n == 2) B();")]
    [InlineData("if (n == 1) A(); if (n == 2) B(); if (n == 1L) C();")]
    [InlineData("if (s is State.A) A(); if (s == State.B) B(); if (s == State.Alias) C();")]
    [InlineData("if (s == 0) A(); if (s == State.A) B(); if (s == State.B) C();")]
    [InlineData("if (n == 1) A(); if (n == 2) B(); if (other == 3) C();")]
    [InlineData("if (n == 1) A(); if (n == 2) B(); if (n == other) C();")]
    [InlineData("if (n == 1) A(); if (n != 2) B(); if (n == 3) C();")]
    [InlineData("if (n == 1) A(); if (n == 2.0) B(); if (n == 3) C();")]
    [InlineData("if (n == 1) A(); if (n == 2) B(); if ((byte)n == 3) C();")]
    [InlineData("if (n == 1) A(); if (n is 2 or 3) B(); if (n == 4) C();")]
    [InlineData("if (n == 1) A(); if (n == 2) B(); if (n == 3) C(); else A();")]
    [InlineData("if (n == 1) A(); else if (n == 2) B(); else if (n == 3) C();")]
    [InlineData("if (n == 1) A(); B(); if (n == 2) B(); if (n == 3) C();")]
    [InlineData("if (n == 1) { if (n == 2) B(); } if (n == 3) C();")]
    [InlineData("switch (other) { case 0: if (n == 1) A(); break; case 1: if (n == 2) B(); if (n == 3) C(); break; }")]
    [InlineData("switch (n) { case 1: A(); break; case 2: B(); break; case 3: C(); break; }")]
    public async Task RAW465_排他的な三連続でなければ報告しない(string body)
    {
        Assert.Empty(await AnalyzeAsync(Wrap(body)));
    }

    /// <summary>
    /// 文やガード節で区切った場合と、別の変数に切り替わった場合を区別します。
    /// </summary>
    [Theory]
    [InlineData("A();", "n")]
    [InlineData("if (n == 0) { return; }", "n")]
    [InlineData("", "other")]
    public async Task RAW465_隣接する区間を別々に報告する(string separator, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        string second = Three.Replace("n ==", name + " ==", StringComparison.Ordinal);
        string source = Wrap(Three + separator + second);
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);

        Assert.Equal(2, diagnostics.Length);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW465", source, source.IndexOf(Three, StringComparison.Ordinal), "if");
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW465", source, source.LastIndexOf(second, StringComparison.Ordinal), "if");
    }

    /// <summary>
    /// 同じ変数に代入する場合でも、未一致時の値を保持できるときだけswitch式を案内します。
    /// </summary>
    [Theory]
    [InlineData(LanguageVersion.CSharp7_3, "int result = 0;", "result = 3;", false)]
    [InlineData(LanguageVersion.CSharp8, "int result = 0;", "result = 3;", true)]
    [InlineData(LanguageVersion.Default, "int result = 0;", "result = 3;", true)]
    [InlineData(LanguageVersion.Default, "int result;", "result = 3;", false)]
    [InlineData(LanguageVersion.Default, "int result = 0;", "other = 3;", false)]
    [InlineData(LanguageVersion.Default, "int result = 0;", "result += 3;", false)]
    [InlineData(LanguageVersion.Default, "int result = 0;", "C(); result = 3;", false)]
    [InlineData(LanguageVersion.Default, "int result = 0;", "C();", false)]
    public async Task RAW465_言語と代入の条件に応じて案内する(
        LanguageVersion version, string declaration, string last, bool suggestExpression)
    {
        string source = Wrap($$"""
            {{declaration}}
            if (n == 1) { result = 1; }
            if (n == 2) { result = 2; }
            if (n == 3) { {{last}} }
            """);
        Diagnostic diagnostic = Assert.Single(await AnalyzeAsync(source, version));
        Assert.Equal("RAW465", diagnostic.Id);
        string message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
        Assert.Contains("switch 文", message, StringComparison.Ordinal);
        Assert.Equal(suggestExpression, message.Contains("switch 式", StringComparison.Ordinal));
    }

    /// <summary>
    /// トップレベルの文を同じ処理単位として検査します。
    /// </summary>
    [Fact]
    public async Task RAW465_トップレベルの独立したif文を検出する()
    {
        const string source = "int n = args.Length; void A() {} void B() {} void C() {} " + Three;
        CSharpCompilation compilation = CSharpCompilation.Create(
            "App", [CSharpSyntaxTree.ParseText(source)], [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.ConsoleApplication));
        Assert.Empty(compilation.GetDiagnostics().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        ImmutableArray<Diagnostic> diagnostics = await compilation.WithAnalyzers([new ExclusiveIfSequenceAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        Assert.Single(diagnostics);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW465", source, source.IndexOf(Three, StringComparison.Ordinal), "if");
    }

    /// <summary>
    /// RAW450と同じ範囲で検査し、生成コードとCoreの解析テストは除外します。
    /// </summary>
    [Theory]
    [InlineData("/repo/src/Subject.cs", "App", 1)]
    [InlineData("/repo/tests/Subject.cs", "App.Tests", 1)]
    [InlineData("/repo/src/Subject.g.cs", "App", 0)]
    [InlineData("/repo/obj/Subject.cs", "App", 0)]
    [InlineData("/repo/tests/Subject.cs", "ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests", 0)]
    public async Task RAW465_適用範囲を区別する(string path, string assembly, int count)
    {
        IReadOnlyCollection<Diagnostic> diagnostics = await AnalyzerTestHelper.AnalyzeAsync(
            Wrap(Three), new ExclusiveIfSequenceAnalyzer(), path, assembly);
        Assert.Equal(count, diagnostics.Count);
        Assert.All(diagnostics, static diagnostic => Assert.Equal("RAW465", diagnostic.Id));
    }

    /// <summary>
    /// 利用先の言語バージョンでコンパイルし、診断を取得します。
    /// </summary>
    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source, LanguageVersion version = LanguageVersion.Default) =>
        LanguageVersionTestHelper.AnalyzeAsync(source, version, new ExclusiveIfSequenceAnalyzer());

    /// <summary>
    /// 検証に使う列挙型とメソッドを定義します。
    /// </summary>
    private static string Wrap(string body) => $$"""
        enum State : byte { A, Alias = A, B, C }
        class Target
        {
            void A() { }
            void B() { }
            void C() { }
            void Test(int n, int other, State s, bool b) { {{body}} }
        }
        """;
}
