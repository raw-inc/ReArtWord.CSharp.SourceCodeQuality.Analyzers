using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 文間の空行を個別または一括で補い、再コンパイルと再解析の結果を確認します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW432CodeFixTests
{
    private const string Header = "class C\n{\n    static void Use(object item) { }\n\n    void M()\n    {\n";
    private const string Footer = "\n    }\n}";
    private const string DisableComments = "[*.cs]\ndotnet_diagnostic.RAW401.severity = none";

    /// <summary>
    /// 同一行の文を分ける際は、折り返した引数ではなく前の文の字下げを引き継ぎます。
    /// </summary>
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public async Task RAW432_入れ子と同一行をまとめて修正する(string newline)
    {
        const string start = Header + "        System.Action work = () =>\n        {\n"
            + "            Use(\n                new[]\n                {\n                    1\n                });";
        const string body = "            Use(\"});\");\n        }; /* 集計 */";
        const string end = "        work();" + Footer;
        string source = start + "\n" + body + "  work();" + Footer;
        string expected = start + "\n\n" + body + "\n\n" + end;
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new StatementSpacingAnalyzer());
        Document document = test.Create(source.Replace("\n", newline, StringComparison.Ordinal));
        Assert.Equal(2, (await test.AnalyzeAsync(document)).Length);
        await test.VerifyAsync(document, expected.Replace("\n", newline, StringComparison.Ordinal));
    }

    /// <summary>
    /// 直前の文も別の行へ移す場合に、個別修正と一括修正で字下げがずれないことを確認します。
    /// </summary>
    [Fact]
    public async Task RAW432_折り返した引数の直後で複数の文を分ける()
    {
        const string call = "Use(\n            new[] {\n                1\n            });";
        const string before = Header + "        " + call;
        const string after = "Use(2);" + Footer;
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new StatementSpacingAnalyzer());
        await test.VerifyAsync(test.Create(before + " " + call + " " + after),
            before + "\n\n        " + call + "\n\n        " + after);
    }

    /// <summary>
    /// 行末コメントに含まれる記号はブロックの開始位置として扱いません。
    /// </summary>
    [Fact]
    public async Task RAW432_コメント内の波括弧で次の空行を禁止しない()
    {
        const string before = Header + "        Use(new[] {\n            1\n        }); // {\n";
        const string after = "        // 次の処理\n        Use(2);" + Footer;
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new StatementSpacingAnalyzer(), new CommentSpacingAnalyzer());
        await test.VerifyAsync(test.Create(before + after), before + "\n" + after);
    }

    /// <summary>
    /// 抑制範囲内ではコメントの直前もRAW432で検査します。
    /// </summary>
    [Fact]
    public async Task RAW432_pragmaでRAW401を無効にした場合も補う()
    {
        const string before = Header + "#pragma warning disable RAW401\n        Use(new[] {\n            1\n        });\n";
        const string after = "        // 次の処理\n        Use(2);\n#pragma warning restore RAW401" + Footer;
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new StatementSpacingAnalyzer(), new CommentSpacingAnalyzer());
        Document document = test.Create(before + after);
        Assert.Equal("RAW432", Assert.Single(await test.AnalyzeAsync(document)).Id);
        await test.VerifyAsync(document, before + "\n" + after);
    }

    /// <summary>
    /// 行末コメントと次の文に付くコメント群の間だけを修正し、同じ不足を重複して報告しません。
    /// </summary>
    [Theory]
    [InlineData(null, "RAW401")]
    [InlineData(DisableComments, "RAW432")]
    public async Task RAW432_独立コメントの前に1件だけ報告する(string? config, string id)
    {
        const string before = Header + "        Use(new[] {\n            1\n        }); // 行末\n";
        const string after = "        /* 説明\n\n           続き */\n        // 次の処理\n        Use(2);" + Footer;
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new StatementSpacingAnalyzer(),
            new CommentSpacingAnalyzer(), new ExecutableBlankLineAnalyzer());
        Document document = test.Create(before + after, config: config);
        Diagnostic diagnostic = Assert.Single(await test.AnalyzeAsync(document));
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal(new TextSpan(before.Length, 0), diagnostic.Location.SourceSpan);
        await test.VerifyAsync(document, before + "\n" + after);
    }

    /// <summary>
    /// 空行不足、過剰、コメント前の不足を同時に修正しても、空行が1行ずつ残ります。
    /// </summary>
    [Fact]
    public async Task RAW432_過剰な空行はRAW431に任せる()
    {
        const string first = Header + "        Use(new[] {\n            1\n        });\n";
        const string second = "        Use(new[] {\n            2\n        });\n";
        const string third = "        Use(new[] {\n            3\n        });\n";
        const string last = "        // 説明\n        Use(4);" + Footer;
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new StatementSpacingAnalyzer(),
            new CommentSpacingAnalyzer(), new ExecutableBlankLineAnalyzer(), new MemberSpacingAnalyzer());
        Document document = test.Create(first + second + "\n\n" + third + last);
        Assert.Equal(["RAW432", "RAW431", "RAW401"], (await test.AnalyzeAsync(document)).Select(static d => d.Id));
        await test.VerifyAsync(document, first + "\n" + second + "\n" + third + "\n" + last);
    }

    /// <summary>
    /// ラムダの内側の文と閉じ波括弧の間や、1行の呼び出し同士には空行を足しません。
    /// </summary>
    [Fact]
    public async Task RAW432_最後の引数がラムダなら呼び出し全体の後だけを修正する()
    {
        const string before = "class C\n{\n    void M(int[] scores)\n    {\n"
            + "        System.Array.ForEach(scores, n =>\n        {\n"
            + "            _ = new[]\n            {\n                n\n            };\n        });\n";
        const string after = "        System.Array.Sort(scores);\n        System.Array.Reverse(scores);" + Footer;
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new StatementSpacingAnalyzer(), new BracePlacementAnalyzer());
        await test.VerifyAsync(test.Create(before + after), before + "\n" + after);
    }

    /// <summary>
    /// トップレベル文ではファイル末尾や型宣言の前に空行を追加しません。
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("\nclass Item { }")]
    public async Task RAW432_トップレベル文の間だけを修正する(string suffix)
    {
        const string first = "int[] a = {\r\n    1\r\n};";
        const string last = "int[] b = {\r\n    2\r\n};";
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new StatementSpacingAnalyzer());
        Document source = test.Create(first + " " + last + suffix);
        Document document = source.Project.WithCompilationOptions(new CSharpCompilationOptions(OutputKind.ConsoleApplication))
            .GetDocument(source.Id)!;
        await test.VerifyAsync(document, first + "\r\n\r\n" + last + suffix);
    }

    /// <summary>
    /// 同じcaseの文を分けるときはタブの字下げと行末コメントを残します。
    /// </summary>
    [Fact]
    public async Task RAW432_case内の同一行を分割する()
    {
        const string first = Header + "\t\tswitch (1)\n\t\t{\n\t\t\tcase 1:\n"
            + "\t\t\t\tUse(\n\t\t\t\t\tnew[] {\n\t\t\t\t\t\t1\n\t\t\t\t\t});";
        const string last = "break; // 終了\n\t\t}" + Footer;
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new StatementSpacingAnalyzer());
        await test.VerifyAsync(test.Create(first + last), first + "\n\n\t\t\t\t" + last);
    }

    /// <summary>
    /// 引数の文字列として渡されるラムダの内側は、一括修正でも編集しません。
    /// </summary>
    [Theory]
    [InlineData("\n            ")]
    [InlineData(" ")]
    public async Task RAW432_取得される式を変える修正は提示しない(string gap)
    {
        const string start = Header + "        void Inspect(System.Action action, "
            + "[System.Runtime.CompilerServices.CallerArgumentExpression(\"action\")] string text = null) { }\n"
            + "        Inspect(() =>\n        {\n            Use(new[] {\n                1\n            });";
        string before = start + gap + "Use(2);\n        });\n";
        const string after = "        Use(3);" + Footer;
        using CodeFixTest test = new(new BlankLineCodeFixProvider(), new StatementSpacingAnalyzer());
        Document document = test.Create(before + after);
        var diagnostics = await test.AnalyzeAsync(document);
        Assert.Equal(2, diagnostics.Length);
        Assert.Empty(await test.ActionsAsync(document, diagnostics[0]));
        Document updated = await test.ApplyAllAsync(document, [diagnostics[1], diagnostics[0]]);
        Assert.Equal(before + "\n" + after, (await updated.GetTextAsync()).ToString());
        Diagnostic remaining = Assert.Single(await test.AnalyzeAsync(updated));
        Assert.Empty(await test.ActionsAsync(updated, remaining));
    }
}
