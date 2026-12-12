using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// 独立したif文の連続数と、ガード節による区切りを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW466IndependentIfSequenceAnalyzerTests
{
    private const string Two = "if (a) { Run(); } if (b) { Run(); }";
    private const string Three = Two + " if (c) { Run(); }";

    /// <summary>
    /// 空白やコメントでは区切らず、先頭のifだけに実際の連続数を示します。
    /// </summary>
    [Theory]
    [InlineData("/*診断位置*/" + Three, 3)]
    [InlineData("/*診断位置*/" + Three + Two, 5)]
    [InlineData("/*診断位置*/if (a) Run(); // 次の条件\n\n if (b) Run(); /* コメント */ if (c) Run();", 3)]
    [InlineData("if (a) return; /*診断位置*/" + Three + " if (b) return;", 3)]
    [InlineData("if (a) { /*診断位置*/" + Three + " } if (b) Run();", 3)]
    [InlineData("switch (n) { case 1: /*診断位置*/" + Three + " break; }", 3)]
    public async Task RAW466_まとまりごとに先頭のifに一件だけ警告する(string body, int count)
    {
        string source = DiagnosticLocationAssert.RemoveMarker(Wrap(body), out int start);
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);

        Diagnostic diagnostic = Assert.Single(diagnostics);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW466", source, start, "if");
        AssertWarning(diagnostic, count);
    }

    /// <summary>
    /// 二連続までは許可し、別の文や階層、else付きの分岐をまたいで数えません。
    /// </summary>
    [Theory]
    [InlineData(Two)]
    [InlineData(Two + " Run(); " + Two)]
    [InlineData(Two + " if (c) { Run(); } else { Run(); } " + Two)]
    [InlineData(Two + " if (c) Run(); else if (a) Run(); " + Two)]
    [InlineData(Two + " if (c) return; " + Two)]
    [InlineData("if (a) { " + Two + " } if (b) Run();")]
    [InlineData("switch (n) { case 1: " + Two + " break; case 2: " + Two + " break; }")]
    public async Task RAW466_同じ並びに三つ以上なければ報告しない(string body)
    {
        Assert.Empty(await AnalyzeAsync(Wrap(body)));
    }

    /// <summary>
    /// 別の文やガード節で区切られた二組を、それぞれの先頭に報告します。
    /// </summary>
    [Theory]
    [InlineData("Run();")]
    [InlineData("if (c) { Run(); return; }")]
    [InlineData("if (c) Run(); else Run();")]
    public async Task RAW466_三連続が二組あれば二件報告する(string separator)
    {
        string source = Wrap(Three + separator + Three);
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);

        Assert.Equal(2, diagnostics.Length);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW466", source, source.IndexOf(Three, StringComparison.Ordinal), "if");
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW466", source, source.LastIndexOf(Three, StringComparison.Ordinal), "if");
        Assert.All(diagnostics, static diagnostic => AssertWarning(diagnostic, 3));
    }

    /// <summary>
    /// 入れ子の内側でも外側でも連続する場合は、階層ごとに数えます。
    /// </summary>
    [Fact]
    public async Task RAW466_内側のifを外側の連続数に含めない()
    {
        string source = Wrap("if (c) { " + Three + " } " + Two);
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);

        Assert.Equal(2, diagnostics.Length);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW466", source, source.IndexOf("if (c)", StringComparison.Ordinal), "if");
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW466", source, source.IndexOf(Three, StringComparison.Ordinal), "if");
        Assert.All(diagnostics, static diagnostic => AssertWarning(diagnostic, 3));
    }

    /// <summary>
    /// 条件成立時にどの経路でも後続の判定を抜けるときは、前後の二連続を合算しません。
    /// </summary>
    [Theory]
    [InlineData("return;")]
    [InlineData("Run(); return;")]
    [InlineData("throw new System.Exception();")]
    [InlineData("break;")]
    [InlineData("continue;")]
    [InlineData("if (a) { return; } else { return; }")]
    [InlineData("if (b) { continue; } else { break; }")]
    public async Task RAW466_ガード節を挟んだ前後の二連続は許可する(string guard)
    {
        string source = Wrap("while (n-- > 0) { " + Two + " if (c) { " + guard + " } " + Two + " }");
        Assert.Empty(await AnalyzeAsync(source));
    }

    /// <summary>
    /// 一部の経路や別の関数だけが終了しても、後続に進めるif文は数えます。
    /// </summary>
    [Theory]
    [InlineData("if (b) { return; }")]
    [InlineData("if (b) { throw new System.Exception(); }")]
    [InlineData("if (b) { continue; }")]
    [InlineData("if (b) { break; }")]
    [InlineData("System.Action action = () => { return; }; action();")]
    [InlineData("void Local() { return; } Local();")]
    [InlineData("while (b) { break; }")]
    [InlineData("switch (n) { case 1: break; }")]
    public async Task RAW466_後続の判定に進める経路があれば数える(string body)
    {
        string source = Wrap("while (n-- > 0) { if (a) Run(); if (b) { " + body + " } if (c) Run(); }");
        AssertWarning(Assert.Single(await AnalyzeAsync(source)), 3);
    }

    /// <summary>
    /// 値を返して終了する場合と、非同期処理や列挙の途中で再開する場合を区別します。
    /// </summary>
    [Theory]
    [InlineData("int", "return n;", "return 0;", false)]
    [InlineData("System.Collections.Generic.IEnumerable<int>", "yield break;", "yield return n;", false)]
    [InlineData("System.Collections.Generic.IEnumerable<int>", "yield return n;", "yield break;", true)]
    [InlineData("async System.Threading.Tasks.Task", "await System.Threading.Tasks.Task.Yield();", "", true)]
    public async Task RAW466_処理の終了と中断を区別する(string signature, string body, string tail, bool resumes)
    {
        string source = Wrap("if (a) Run(); if (b) { " + body + " } if (c) Run(); " + tail, signature);
        ImmutableArray<Diagnostic> diagnostics = await AnalyzeAsync(source);

        if (resumes)
        {
            AssertWarning(Assert.Single(diagnostics), 3);
        }
        else
        {
            Assert.Empty(diagnostics);
        }
    }

    /// <summary>
    /// トップレベルの文も同じ並びとして検査します。
    /// </summary>
    [Fact]
    public async Task RAW466_トップレベルの独立したif文を検出する()
    {
        const string source = "bool a = args.Length > 0, b = args.Length > 1, c = args.Length > 2; void Run() { } " + Three;
        CSharpCompilation compilation = CSharpCompilation.Create(
            "App", [CSharpSyntaxTree.ParseText(source)], [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.ConsoleApplication));
        Assert.Empty(compilation.GetDiagnostics().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        ImmutableArray<Diagnostic> diagnostics = await compilation.WithAnalyzers([new IndependentIfSequenceAnalyzer()]).GetAnalyzerDiagnosticsAsync();
        AssertWarning(Assert.Single(diagnostics), 3);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW466", source, source.IndexOf(Three, StringComparison.Ordinal), "if");
    }

    /// <summary>
    /// 利用先のテストも検査し、生成コードとCoreの解析テストは除外します。
    /// </summary>
    [Theory]
    [InlineData("/repo/src/Subject.cs", "App", 1)]
    [InlineData("/repo/tests/Subject.cs", "App.Tests", 1)]
    [InlineData("/repo/src/Subject.g.cs", "App", 0)]
    [InlineData("/repo/obj/Subject.cs", "App", 0)]
    [InlineData("/repo/tests/Subject.cs", "ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests", 0)]
    public async Task RAW466_適用範囲を区別する(string path, string assembly, int count)
    {
        IReadOnlyCollection<Diagnostic> diagnostics = await AnalyzerTestHelper.AnalyzeAsync(
            Wrap(Three), new IndependentIfSequenceAnalyzer(), path, assembly);
        Assert.Equal(count, diagnostics.Count);
        Assert.All(diagnostics, static diagnostic => AssertWarning(diagnostic, 3));
    }

    /// <summary>
    /// 条件の排他性を前提としない診断文と既定の重大度を確認します。
    /// </summary>
    private static void AssertWarning(Diagnostic diagnostic, int count)
    {
        Assert.Equal("RAW466", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("可読性", diagnostic.Descriptor.Category);
        Assert.Equal($"if 文が{count}個連続しています。条件の整理や処理の共通化を検討してください。",
            diagnostic.GetMessage(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 検査対象のコードをコンパイルし、診断を取得します。
    /// </summary>
    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source) =>
        LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new IndependentIfSequenceAnalyzer());

    /// <summary>
    /// 独立した条件と検査対象のメソッドを定義します。
    /// </summary>
    private static string Wrap(string body, string signature = "void") => $$"""
        class Target
        {
            void Run() { }
            {{signature}} Test(bool a, bool b, bool c, int n) { {{body}} }
        }
        """;
}
