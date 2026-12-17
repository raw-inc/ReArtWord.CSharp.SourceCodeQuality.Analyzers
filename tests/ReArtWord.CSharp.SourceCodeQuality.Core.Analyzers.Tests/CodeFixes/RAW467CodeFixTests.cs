using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 外側の初期化子の修正で、引数や初期化子の中身が変わらないことを検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW467CodeFixTests
{
    /// <summary>
    /// 型名を省略した生成式と明示した生成式が入れ子でも、各診断が指す範囲だけを削除します。
    /// </summary>
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task RAW467_入れ子の初期化子を個別にも一括でも修正できる(string newline)
    {
        using CodeFixTest test = new(new OuterInitializerCodeFixProvider(), new OuterInitializerAnalyzer());
        Document document = test.Create(Sample("\t ", "\n        "));
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.Equal(2, diagnostics.Length);
        Assert.All(diagnostics, static diagnostic => Assert.Equal("RAW467", diagnostic.Id));

        var action = Assert.Single(await test.ActionsAsync(document, diagnostics[0]));
        Document single = await CodeFixTest.ApplyAsync(document, action);
        Assert.Equal(Sample("", "\n        "), (await single.GetTextAsync()).ToString());
        Assert.Single(await test.AnalyzeAsync(single));

        Document batch = await test.ApplyAllAsync(document, [diagnostics[1], diagnostics[0], diagnostics[0]]);
        Assert.Equal(Sample("", ""), (await batch.GetTextAsync()).ToString());
        Assert.Equal(await TokensAsync(document), await TokensAsync(batch));
        Assert.Empty(await test.AnalyzeAsync(batch));

        string Sample(string first, string last) => $$"""
            class Layer
            {
                public Layer(object item) { }
                public Layer(int index, System.Action draw) { }
                public int Opacity;

                Layer Create()
                {
                    return new(new Layer(1, () =>
                    {
                        Opacity++;
                    }){{first}}{
                        Opacity = 50
                    }){{last}}{
                        Opacity = 80
                    };
                }
            }
            """.ReplaceLineEndings(newline);
    }

    /// <summary>
    /// 引数自身の初期化子や単一パラメーターのラムダ本体を検査します。
    /// </summary>
    [Theory]
    [InlineData("new Item\n{\n    Size = 1\n}")]
    [InlineData("item: new()\n{\n    Size = 1\n}")]
    [InlineData("new[]\n{\n    1, 2\n}")]
    [InlineData("new System.Collections.Generic.List<int>\n{\n    1, 2\n}")]
    [InlineData("new\n{\n    Size = 1\n}")]
    [InlineData("n =>\n{\n    return n;\n}")]
    public async Task RAW467_最後の引数の改行を残す(string argument)
    {
        using CodeFixTest test = new(new OuterInitializerCodeFixProvider(), new OuterInitializerAnalyzer());
        string start = """
            class Item
            {
                public int Size;
                public Item() { }
                public Item(Item item) { }
                public Item(object value) { }
                public Item(System.Func<int, int> value) { }
                Item Make() =>
            """ + " new Item(" + argument + ")";
        const string end = "{ Size = 2 }; }";
        await test.VerifyAsync(test.Create(start + " " + end), start + end);
    }

    /// <summary>
    /// 引数を折り返しただけの場合や、末尾の波括弧が別の構文に属する場合は対象外です。
    /// </summary>
    [Fact]
    public async Task RAW467_通常の引数や制御ブロックを変更しない()
    {
        using CodeFixTest test = new(new OuterInitializerCodeFixProvider(), new OuterInitializerAnalyzer());
        const string source = """
            class Frame
            {
                public Frame(object item) { }
                public Frame(object item, int order) { }
                public Frame(System.Func<Frame> factory) { }
                public int Size;

                void Create(int value)
                {
                    Frame a = new(value)
                    { Size = 1 };
                    Frame b = new(
                        a,
                        value)
                    { Size = 2 };
                    Frame c = new(new Frame(a)
                    {
                        Size = 3
                    }, value)
                    { Size = 4 };
                    Frame d = new(new Frame(a)
                    { Size = 5 })
                    { Size = 6 };
                    Frame e = new(() => new Frame(a)
                    {
                        Size = 7
                    }) { Size = 8 };
                    Frame f = new(() => { return a; }) { Size = 9 };
                    Frame g = new(value switch
                    {
                        _ => a
                    }) { Size = 10 };
                    Frame h = new(delegate
                    {
                        return a;
                    }) { Size = 11 };
                    Frame i = new(() =>
                    {
                        return a;
                    });
                    if (a is Frame
                    {
                        Size: 1
                    }) { a.Size++; }
                }
            }
            """;
        Assert.Empty(await test.AnalyzeAsync(test.Create(source)));
    }

    /// <summary>
    /// 文字列として渡る式を個別修正から除き、一括修正では文字列を明示した呼び出しだけを変更します。
    /// </summary>
    [Fact]
    public async Task RAW467_呼び出し先が受け取る引数の文字列を保持する()
    {
        using CodeFixTest test = new(new OuterInitializerCodeFixProvider(), new OuterInitializerAnalyzer());
        Document document = test.Create(Sample(" "));
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.Equal(2, diagnostics.Length);
        Assert.Empty(await test.ActionsAsync(document, diagnostics[0]));
        Document updated = await test.ApplyAllAsync(document, [diagnostics[1], diagnostics[0]]);
        Assert.Equal(Sample(""), (await updated.GetTextAsync()).ToString());
        Assert.Single(await test.AnalyzeAsync(updated));

        static string Sample(string gap) => $$"""
            using System.Runtime.CompilerServices;
            record Album(object Content)
            {
                public int Size;
                void Check(Album item, [CallerArgumentExpression("item")] string text = "") { }
                void Run()
                {
                    Check(new(new Album(1)
                    {
                        Size = 1
                    }) { Size = 2 });
                    Check(new(new Album(3)
                    {
                        Size = 3
                    }){{gap}}{ Size = 4 }, "sample");
                }
            }
            """;
    }

    /// <summary>
    /// RAW456で整列した三項演算子を維持するために診断範囲外の字下げも変える必要があれば、修正を見送ります。
    /// </summary>
    [Fact]
    public async Task RAW467_整列済みのコロンをずらさない()
    {
        using CodeFixTest test = new(new OuterInitializerCodeFixProvider(),
            new OuterInitializerAnalyzer(), new TernaryExpressionStyleAnalyzer());
        const string start = "record Item(object Data) { public int Size; Item Make(bool full) => new(new Item(1)\n{\n    Size = 1\n})";
        const string line = "{ Size = full ";
        string end = line + "? 2\n" + new string(' ', line.Length) + ": 1 }; }";
        Document document = test.Create(start + "\n" + end);
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document));
        Assert.Equal("RAW467", diagnostic.Id);
        Assert.Empty(await test.ActionsAsync(document, diagnostic));

        Document disabled = test.Create(start + "\n" + end, config: "[*.cs]\ndotnet_diagnostic.RAW456.severity = none");
        await test.VerifyAsync(disabled, start + end);
    }

    /// <summary>
    /// 空白を除いたトークンの種類と表記を出現順に取得します。
    /// </summary>
    private static async Task<(int Kind, string Text)[]> TokensAsync(Document document)
    {
        SyntaxNode? root = await document.GetSyntaxRootAsync();
        Assert.NotNull(root);
        return [.. root.DescendantTokens().Select(static token => (token.RawKind, token.Text))];
    }
}
