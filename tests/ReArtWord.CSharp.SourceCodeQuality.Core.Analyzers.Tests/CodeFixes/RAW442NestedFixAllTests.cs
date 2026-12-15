using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using ReArtWord.CSharp.SourceCodeQuality.Core.CodeFixes;
using ReArtWord.CSharp.SourceCodeQuality.Tests;

namespace ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers.Tests.CodeFixes;

/// <summary>
/// 入れ子の閉じ波括弧が同じ位置に来る場合の改行と分岐を検証します。
/// </summary>
// 抑制理由: xUnitの同期コンテキストを維持するためです。
[SuppressMessage("Reliability", "CA2007", Justification = "xUnitテストではConfigureAwaitを付けません。")]
public sealed class RAW442NestedFixAllTests
{
    /// <summary>
    /// 2段・3段の if とループの混在について、個別適用と一括適用の結果を全文で比較します。
    /// </summary>
    [Theory]
    [InlineData(2, "\n", false)]
    [InlineData(2, "\r\n", true)]
    [InlineData(3, "\r\n", false)]
    [InlineData(3, "\n", true)]
    [InlineData(1, "\n", false)]
    [InlineData(1, "\r\n", true)]
    public async Task RAW442_同じ位置でブロックを閉じても空白行を残さない(int depth, string newline, bool comment)
    {
        using CodeFixTest test = new(new BraceCodeFixProvider(), new ControlFlowStyleAnalyzer(), new BracePlacementAnalyzer());
        const string header = "public class C\n{\n    public static int Run(bool a, bool b, bool c)\n    {\n        int n = 0;\n";
        const string end = "\n        return n;\n    }\n}";
        string body = depth switch
        {
            1 => "if (a) while (n < 2) n++; else n = 3;",
            2 => "if (a) if (b) n = 1; else n = 2; else n = 3;",
            _ => "if (a) if (b) if (c) n = 1; else n = 4; else n = 2; else n = 3;",
        };
        const string loop = """
            if (a)
            {
                while (n < 2)
                {
                    n++;
                }
            }
            else
            {
                n = 3;
            }
            """;
        const string two = """
            if (a)
            {
                if (b)
                {
                    n = 1;
                }
                else
                {
                    n = 2;
                }
            }
            else
            {
                n = 3;
            }
            """;
        const string three = """
            if (a)
            {
                if (b)
                {
                    if (c)
                    {
                        n = 1;
                    }
                    else
                    {
                        n = 4;
                    }
                }
                else
                {
                    n = 2;
                }
            }
            else
            {
                n = 3;
            }
            """;
        string formatted = depth switch { 1 => loop, 2 => two, _ => three };
        if (comment)
        {
            string statement = depth == 1 ? "n++;" : "n = 2;";
            body = body.Replace(statement, statement + " /* keep */", StringComparison.Ordinal);
            formatted = formatted.Replace(statement, statement + " /* keep */", StringComparison.Ordinal);
        }

        string source = (header + "        " + body + end).ReplaceLineEndings(newline);
        string expected = (header + "        " + formatted.ReplaceLineEndings("\n        ") + end).ReplaceLineEndings(newline);
        Document before = test.Create(source);
        await test.VerifyAsync(before, expected);

        var diagnostics = await test.AnalyzeAsync(before);
        Document reversed = await test.ApplyAllAsync(before, [.. diagnostics.Reverse()]);
        Assert.Equal(expected, (await reversed.GetTextAsync()).ToString());
        await CheckBranchesAsync(before, reversed);
    }

    /// <summary>
    /// else の直前に空白がない場合も、改行は1回だけ挿入します。
    /// </summary>
    [Fact]
    public async Task RAW442_elseの直前に空白がない場合も揃える()
    {
        using CodeFixTest test = new(new BraceCodeFixProvider(), new ControlFlowStyleAnalyzer());
        const string start = "class C { int M(bool a, bool b)\n{\n";
        const string end = "\n} }";
        Document source = test.Create(start + "if(a) if(b) return 1;else return 2;else return 3;" + end);
        const string expected = "if(a)\n{\n    if(b)\n    {\n        return 1;\n    }\n    else\n    {\n        return 2;\n    }\n}\nelse\n{\n    return 3;\n}";
        await test.VerifyAsync(source, start + expected + end);
    }

    /// <summary>
    /// 条件の組み合わせごとに、修正前後の戻り値を比較します。
    /// </summary>
    private static async Task CheckBranchesAsync(Document before, Document after)
    {
        var original = await CompileAsync(before);
        var changed = await CompileAsync(after);
        for (int mask = 0; mask < 8; mask++)
        {
            bool a = (mask & 1) != 0;
            bool b = (mask & 2) != 0;
            bool c = (mask & 4) != 0;
            Assert.Equal(original(a, b, c), changed(a, b, c));
        }
    }

    /// <summary>
    /// 検証用メソッドをコンパイルして取得します。
    /// </summary>
    private static async Task<Func<bool, bool, bool, int>> CompileAsync(Document document)
    {
        Compilation? compilation = await document.Project.GetCompilationAsync();
        using MemoryStream stream = new();
        Assert.True(compilation!.Emit(stream).Success);
        var method = System.Reflection.Assembly.Load(stream.ToArray()).GetType("C")!.GetMethod("Run")!;
        return method.CreateDelegate<Func<bool, bool, bool, int>>();
    }
}
