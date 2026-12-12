using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// クラスの値型化を提案する条件と、参照のまま扱う必要がある例を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW174ClassValueTypeAnalyzerTests
{
    private const string Cell = "internal sealed class Cell { public Cell(int x) { X = x; } public int X { get; } }";

    /// <summary>
    /// 自動プロパティを一度だけ数え、単純な値の計算を許可します。
    /// </summary>
    [Theory]
    [InlineData("internal sealed class /*診断位置*/Cell { public long X { get; init; } public long Y { get; init; } }")]
    [InlineData("class Host { private sealed class /*診断位置*/Cell { public int X { get; } public bool Includes(int v) => X <= v; } }")]
    [InlineData("internal sealed class /*診断位置*/Cell(string text, object token) { public string Text { get; } = text; public object Token { get; } = token; }")]
    [InlineData("internal sealed class /*診断位置*/Cell { public readonly int X; public static decimal State; public bool Valid() { return X != 0; } }")]
    [InlineData("internal sealed class /*診断位置*/Cell { public System.Guid Id { get; } }")]
    [InlineData("internal sealed class /*診断位置*/Cell { public int X { get; } } class Caller { void Add(System.Collections.Generic.List<Cell> cells) { for(int i=0;i<5;i++) cells.Add(new Cell()); } }")]
    public async Task RAW174_型名に一度だけ警告する(string sample)
    {
        ArgumentNullException.ThrowIfNull(sample);
        string source = DiagnosticLocationAssert.RemoveMarker(sample, out int start);
        ImmutableArray<Diagnostic> diagnostics = await LanguageVersionTestHelper.AnalyzeAsync(
            source, LanguageVersion.Default, new ClassValueTypeAnalyzer());

        Diagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("設計", diagnostic.Descriptor.Category);
        Assert.Contains("readonly struct", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW174", source, start, "Cell");
    }

    /// <summary>
    /// 外部契約や書き換え可能な状態を持つ型、サイズ不明の型は変更しません。
    /// </summary>
    [Theory]
    [InlineData("public sealed class Cell { public int X { get; } }")]
    [InlineData("class Cell { public int X { get; } }")]
    [InlineData("class Base { } sealed class Cell : Base { public int X { get; } }")]
    [InlineData("sealed class Cell { public static int X { get; } }")]
    [InlineData("sealed class Cell { public int X { get; private set; } }")]
    [InlineData("sealed class Cell { public int X; }")]
    [InlineData("sealed class Cell { public int X { get; } public event System.Action Changed; }")]
    [InlineData("sealed class Cell { public System.Collections.Generic.List<int> X { get; } }")]
    [InlineData("sealed class Cell { public int[] X { get; } }")]
    [InlineData("sealed class Cell : System.IDisposable { public int X { get; } public void Dispose() { } }")]
    [InlineData("sealed class Cell { public int X { get; } ~Cell() { } }")]
    [InlineData("sealed class Cell(int x) { public int X { get; } = x > 0 ? x : throw new System.Exception(); }")]
    [InlineData("sealed class Cell { public int X { get; } public Cell(int x) { System.ArgumentOutOfRangeException.ThrowIfNegative(x); X = x; } }")]
    [InlineData("sealed class Cell { private Cell(int x) { X=x; } public int X { get; } }")]
    [InlineData("sealed class Cell { public Cell Next { get; } }")]
    [InlineData("sealed class Cell<T> { public T X { get; } }")]
    [InlineData("sealed class Cell { public decimal X { get; } public byte Y { get; } }")]
    [InlineData("sealed class Cell { public byte X { get; } public long Y { get; } public byte Z { get; } }")]
    [InlineData("sealed class Cell { public int X { get; } public override int GetHashCode() => 42; }")]
    [InlineData("sealed class Cell { public int X { get; } = 1; }")]
    [InlineData("sealed class Cell { public int X { get; } internal Cell() { X = 1; } }")]
    [InlineData("sealed class Cell { public int X { get; } } class Holder<T> where T : class { } class Owner { Holder<Cell> field; }")]
    [InlineData("sealed class Cell { public int X { get; } } class Owner { System.Collections.Generic.Dictionary<Cell, int> map; }")]
    [InlineData("interface ICell {} sealed class Cell : ICell { public int X { get; } } class Owner { ICell Make() => new Cell(); }")]
    [InlineData("[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, Size = 48)] sealed class Cell { public int X { get; } }")]
    [InlineData("sealed record Cell(int X);")]
    [InlineData("readonly record struct Cell(int X);")]
    public async Task RAW174_移行を勧めない宣言を除外する(string source)
    {
        Assert.Empty(await LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new ClassValueTypeAnalyzer()));
    }

    /// <summary>
    /// 別のクラスからの使い方も含め、参照の意味が変わる例を除外します。
    /// </summary>
    [Theory]
    [InlineData("lock (x) { }")]
    [InlineData("_ = ReferenceEquals(x, y);")]
    [InlineData("_ = x.Equals(y);")]
    [InlineData("_ = x.GetHashCode();")]
    [InlineData("x ??= y;")]
    [InlineData("_ = x == y;")]
    [InlineData("_ = x != null;")]
    [InlineData("_ = x is not null;")]
    [InlineData("_ = x ?? y;")]
    [InlineData("_ = x?.X;")]
    [InlineData("Cell? value = x;")]
    [InlineData("Cell value = null;")]
    [InlineData("Cell value = default;")]
    [InlineData("object boxed = x;")]
    [InlineData("void Use<T>(T v) where T : class { } Use(x);")]
    public async Task RAW174_参照型に依存する操作があれば報告しない(string operation)
    {
        string source = Cell + $" class UseCell {{ void Test(Cell x, Cell y) {{ {operation} }} }}";
        Assert.Empty(await LanguageVersionTestHelper.AnalyzeAsync(source, LanguageVersion.Default, new ClassValueTypeAnalyzer()));
    }

    /// <summary>
    /// 言語バージョンによって使用可能な構文だけを案内します。
    /// </summary>
    [Theory]
    [InlineData(LanguageVersion.CSharp7_1, 0)]
    [InlineData(LanguageVersion.CSharp7_2, 1)]
    public async Task RAW174_読み取り専用構造体を使用できる環境に限る(LanguageVersion version, int count)
    {
        Assert.Equal(count, (await LanguageVersionTestHelper.AnalyzeAsync(Cell, version, new ClassValueTypeAnalyzer())).Length);
        if (count > 0)
        {
            string fixedSource = Cell.Replace("sealed class", "readonly struct", StringComparison.Ordinal);
            Assert.Empty(await LanguageVersionTestHelper.AnalyzeAsync(fixedSource, version, new ClassValueTypeAnalyzer()));
        }
    }

    /// <summary>
    /// 自動プロパティ、列挙型、入れ子の構造体、ポインター幅とパディングを考慮します。
    /// </summary>
    [Theory]
    [InlineData(Platform.X64, "public object X { get; } public object Y { get; } public int Z { get; }", 0)]
    [InlineData(Platform.X86, "public object X { get; } public object Y { get; } public int Z { get; }", 1)]
    [InlineData(Platform.AnyCpu, "public object X { get; } public object Y { get; } public int Z { get; }", 0)]
    [InlineData(Platform.X64, "public Pair X { get; } public Tag Y { get; } public int Z { get; }", 1)]
    [InlineData(Platform.X64, "public Tag X { get; } public Pair Y { get; } public long Z { get; }", 0)]
    public async Task RAW174_対象環境に合わせてサイズを求める(Platform platform, string members, int count)
    {
        string source = "enum Tag : byte { A } readonly struct Pair { public readonly int X, Y; } sealed class Cell { " + members + " }";
        CSharpCompilation compilation = CSharpCompilation.Create(
            "App", [CSharpSyntaxTree.ParseText(source)], [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, platform: platform));
        Assert.Empty(compilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error));
        ImmutableArray<Diagnostic> diagnostics = await compilation.WithAnalyzers([new ClassValueTypeAnalyzer()]).GetAnalyzerDiagnosticsAsync();

        Assert.Equal(count, diagnostics.Length);
        Assert.All(diagnostics, static diagnostic => Assert.Equal("RAW174", diagnostic.Id));
    }

    /// <summary>
    /// 閾値はプロジェクト、共通設定、既定値の順で適用します。
    /// </summary>
    [Theory]
    [InlineData("24", "16", 0)]
    [InlineData("16", "24", 1)]
    [InlineData("24", "0", 1)]
    [InlineData("23", "-1", 0)]
    [InlineData("24", "1.5", 1)]
    [InlineData("invalid", "", 0)]
    public async Task RAW174_有効な上限を優先する(string common, string project, int count)
    {
        const string source = "sealed class Cell { public readonly long X, Y, Z; }";
        Dictionary<string, string> files = new()
        {
            ["Directory.Build.props"] = $"<Project><RAW174MaxEstimatedStructSize>{common}</RAW174MaxEstimatedStructSize></Project>",
            ["App.csproj"] = $"<Project><RAW174MaxEstimatedStructSize>{project}</RAW174MaxEstimatedStructSize></Project>",
        };
        IReadOnlyCollection<Diagnostic> diagnostics = await AnalyzerTestHelper.AnalyzeAsync(
            source, new ClassValueTypeAnalyzer(), "src/Cell.cs", "App", files);

        Assert.Equal(count, diagnostics.Count);
        Assert.All(diagnostics, static diagnostic => Assert.Equal("RAW174", diagnostic.Id));
    }

    /// <summary>
    /// 部分宣言と別ファイルでの参照をまとめて判定します。
    /// </summary>
    [Theory]
    [InlineData("int Y { get; }", "", 1)]
    [InlineData("int Y { get; set; }", "", 0)]
    [InlineData("int Y { get; }", "object Test(Cell x) => x;", 0)]
    public async Task RAW174_部分宣言の重複や別ファイルの見落としを防ぐ(string member, string use, int count)
    {
        Dictionary<string, string> sources = new()
        {
            ["/repo/src/A.cs"] = "sealed partial class Cell { public int X { get; } }",
            ["/repo/src/B.cs"] = "partial class Cell { " + member + " }",
            ["/repo/src/C.cs"] = "class UseCell { " + use + " }",
        };
        Assert.Equal(count, (await AnalyzerTestHelper.AnalyzeAsync(sources, new ClassValueTypeAnalyzer(), "App")).Count);
    }

    /// <summary>
    /// 生成コードとテストは対象外です。
    /// </summary>
    [Theory]
    [InlineData("/repo/src/Cell.g.cs", "App")]
    [InlineData("/repo/src/Cell.cs", "App.Tests")]
    [InlineData("/repo/tests/Cell.cs", "App")]
    public async Task RAW174_本番コード以外は報告しない(string path, string assembly)
    {
        Assert.Empty(await AnalyzerTestHelper.AnalyzeAsync(Cell, new ClassValueTypeAnalyzer(), path, assembly));
    }
}
