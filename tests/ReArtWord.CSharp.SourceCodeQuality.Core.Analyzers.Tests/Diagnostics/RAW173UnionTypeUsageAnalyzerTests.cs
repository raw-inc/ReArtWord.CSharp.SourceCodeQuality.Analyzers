using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.Diagnostics;

/// <summary>
/// Union型の宣言と使用箇所、格納方法に応じた診断を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW173UnionTypeUsageAnalyzerTests
{
    // テストで参照するRoslyn 4.13ではunion構文を使えないため、型の契約をC#で定義します。
    private const string Contracts = """
        namespace System.Runtime.CompilerServices
        {
            public sealed class UnionAttribute : System.Attribute { }
            public interface IUnion { object Value { get; } }
        }
        """;

    private const string Library = """
        using System.Runtime.CompilerServices;
        namespace Orders
        {
            [Union]
            public readonly struct Result<T> : IUnion
            {
                public object Value { get; }
                [CompilerGenerated] public Result(T value) { Value = value; }
                [CompilerGenerated] public Result(string value) { Value = value; }
            }
        }
        """;

    /// <summary>
    /// 型の宣言や明示的な型の使用ごとに報告し、値を参照するだけの箇所には重ねません。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW173_宣言と型の使用位置だけに警告する()
    {
        const string source = """
            using System.Runtime.CompilerServices;
            [Union]
            public readonly struct OrderId
            {
                public OrderId(int value) { Value = value; }
                public OrderId(string value) { Value = value; }
                public object Value { get; }
            }
            public class Service
            {
                public OrderId Read(OrderId input)
                {
                    OrderId copy = input;
                    return copy;
                }
            }
            """;
        IReadOnlyCollection<Diagnostic> diagnostics = await AnalyzerTestHelper.AnalyzeAsync(
            source + Contracts, new UnionTypeUsageAnalyzer(), "/repo/src/Service.cs", "Orders");

        Assert.Equal(4, diagnostics.Count);
        foreach (string declaration in new[] { "OrderId\n", "OrderId Read", "OrderId input", "OrderId copy" })
        {
            DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW173", source, source.IndexOf(declaration, StringComparison.Ordinal), "OrderId");
        }

        Assert.All(diagnostics, static diagnostic =>
        {
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
            Assert.Equal("設計", diagnostic.Descriptor.Category);
            Assert.DoesNotContain("ボックス化", diagnostic.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        });
    }

    /// <summary>
    /// 別アセンブリのUnion型について、構築後のケースの型と別名を照合します。
    /// </summary>
    /// <param name="argument">型引数です。</param>
    /// <param name="boxes">値型の格納コストを案内するかどうかです。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("int", true)]
    [InlineData("System.DateTime", true)]
    [InlineData("System.Exception", false)]
    public async Task RAW173_参照先の型引数に合わせて警告する(string argument, bool boxes)
    {
        MetadataReference runtime = MetadataReference.CreateFromFile(typeof(object).Assembly.Location);
        CSharpCompilationOptions options = new(OutputKind.DynamicallyLinkedLibrary);
        CSharpCompilation library = CSharpCompilation.Create(
            "Types", [CSharpSyntaxTree.ParseText(Library + Contracts)], [runtime], options);
        using MemoryStream stream = new();
        Assert.True(library.Emit(stream).Success);

        string source = $$"""
            using Id = Orders.Result<{{argument}}>;
            public class Service
            {
                public Id Read(global::Orders.Result<{{argument}}> value) => value;
            }
            """;
        CSharpCompilation compilation = CSharpCompilation.Create(
            "Application", [CSharpSyntaxTree.ParseText(source, path: "/repo/src/Service.cs")],
            [runtime, MetadataReference.CreateFromImage(stream.ToArray())], options);
        Assert.Empty(compilation.GetDiagnostics().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        ImmutableArray<Diagnostic> diagnostics = await compilation.WithAnalyzers([new UnionTypeUsageAnalyzer()]).GetAnalyzerDiagnosticsAsync();

        Assert.Equal(3, diagnostics.Length);
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW173", source, source.IndexOf("Result", StringComparison.Ordinal), "Result");
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW173", source, source.IndexOf("Id Read", StringComparison.Ordinal), "Id");
        DiagnosticLocationAssert.ContainsAt(diagnostics, "RAW173", source, source.LastIndexOf("Result", StringComparison.Ordinal), "Result");
        Assert.All(diagnostics, diagnostic =>
        {
            string message = diagnostic.GetMessage(CultureInfo.InvariantCulture);
            Assert.Equal(boxes, message.Contains("ボックス化", StringComparison.Ordinal));
            Assert.Equal(boxes, message.Contains("アンボックス化", StringComparison.Ordinal));
        });
    }

    /// <summary>
    /// 独自の値格納を行うUnion型ではボックス化を断定しません。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW173_独自実装には一般的な案内を出す()
    {
        const string source = """
            using System.Runtime.CompilerServices;
            [Union]
            public readonly struct Custom : IUnion
            {
                private readonly int number;
                private readonly string text;
                public Custom(int value) { number = value; text = null; }
                public Custom(string value) { text = value; number = 0; }
                public object Value => text ?? (object)number;
                public bool HasValue => true;
                public bool TryGetValue(out int value) { value = number; return text == null; }
                public bool TryGetValue(out string value) { value = text; return text != null; }
            }
            """;
        Diagnostic diagnostic = Assert.Single(await AnalyzerTestHelper.AnalyzeAsync(
            source + Contracts, new UnionTypeUsageAnalyzer(), "/repo/src/Custom.cs", "App"));

        Assert.Equal("RAW173", diagnostic.Id);
        Assert.Equal("Union 型 'Custom' は非推奨です。状態を明示できる型を検討してください。",
            diagnostic.GetMessage(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// 同名の型、属性やLINQのメソッドをUnion型と誤認しません。
    /// </summary>
    /// <returns>検証処理です。</returns>
    [Fact]
    public async Task RAW173_名前が同じだけの型やメソッドは検出しない()
    {
        const string source = """
            using System.Linq;
            class Union { }
            class UnionAttribute : System.Attribute { }
            [UnionAttribute] class Other { public object Value => null; }
            class Target
            {
                Union Read(Union item) => item;
                object Join(int[] a, int[] b) => a.Union(b);
            }
            """;
        Assert.Empty(await AnalyzerTestHelper.AnalyzeAsync(
            source + Contracts, new UnionTypeUsageAnalyzer(), "/repo/src/Target.cs", "App", preprocessorSymbols: ["NET11_0"]));
    }

    /// <summary>
    /// 設計規則の対象外となるテストと生成コードには報告しません。
    /// </summary>
    /// <param name="path">ソースのファイル名です。</param>
    /// <param name="assembly">アセンブリ名です。</param>
    /// <returns>検証処理です。</returns>
    [Theory]
    [InlineData("/repo/tests/Target.cs", "App")]
    [InlineData("/repo/src/Target.cs", "App.Tests")]
    [InlineData("/repo/src/Target.g.cs", "App")]
    public async Task RAW173_テストと生成コードを除外する(string path, string assembly)
    {
        const string source = Library + Contracts + "class Target { Orders.Result<int> value; }";
        Assert.Empty(await AnalyzerTestHelper.AnalyzeAsync(source, new UnionTypeUsageAnalyzer(), path, assembly));
    }
}
