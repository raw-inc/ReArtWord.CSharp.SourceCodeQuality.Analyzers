# Core のルール

[ドキュメント一覧](../README.md) · [導入する](../guides/installation.md) · [検査を設定する](../guides/configuration.md)

C#の設計、コメント、例外処理、書式、非同期処理、命名を検査します。
v1.4.0では85種類の規則を提供します。既定値が `Error` の規則はエラー、`Warning` は警告として報告します。
`Disabled` は明示的に有効化するまで検査しません。

## 適用範囲

表の「テストを除く」は、アセンブリ名が `.Tests` で終わるコード、またはパスに `tests` フォルダーを含むコードを対象外にする規則です。
「テストも含む」は、通常のコードとテストコードの両方に適用します。

生成コードと `obj` 配下は対象外です。`.g.cs`、`.g.i.cs`、`.designer.cs`、`.generated.cs`、`AssemblyInfo.cs` も除外します。
`RAW301` は、`AdditionalFiles` に登録した `.props`、`.targets`、`.csproj` の `NoWarn` を検査します。
文字参照を含む診断IDは展開後の値で判定し、元の XML 上の位置を示します。
XMLコメント内の要素や診断IDは対象外です。XMLが不正なファイルやDTDを含むファイルは検査しません。

規則ごとに対象の.NETバージョンや構文上の条件があります。該当する条件は検査内容の欄に記載しています。

### コード修正

| 適用方法 | 診断ID |
| --- | --- |
| 個別修正・一括修正 | RAW401、RAW402、RAW430、RAW431、RAW432、RAW441、RAW442、RAW451、RAW452、RAW454、RAW456、RAW457、RAW458、RAW459、RAW463、RAW467、RAW468、RAW469 |
| 個別修正のみ | RAW120A、RAW120B、RAW340、RAW420、RAW421、RAW460、RAW612 |

呼び出し先が `CallerArgumentExpression` で引数の式を文字列として受け取る場合、その文字列が変わる修正は提示しません。
たとえば `Check(a+b)` で `"a+b"` が渡される場合は、式の空白も維持します。文字列を明示的に指定した呼び出しは通常どおり修正できます。

RAW456 が有効な場合、別の規則の修正で `?` の表示桁が動くと、整列済みの `:` の字下げも調整します。
改名など、字下げを変更できない操作で桁がずれる場合は、修正候補を出しません。

### Unityでの適用範囲

[`TargetArchitecture` に `Unity` を指定](../guides/configuration.md#unity向けに設定する)すると、次の例外を適用します。

| 規則 | 検査から除外するもの |
| --- | --- |
| RAW170 | `MonoBehaviour`・`ScriptableObject` の派生型や `[Serializable]` の型で、Unityが保存するコレクションフィールド |
| RAW174・RAW175 | `[Serializable]` を付けた型や、`[SerializeReference]` の参照先など、Unity が保存する型 |
| RAW460 | `UnityEngine.Object` の比較演算子を使うnull判定。破棄済みのオブジェクトを判定するため |
| RAW601・RAW610・RAW611 | `Start()`、`Update()`、`Awake()` など、宣言元の型とシグネチャがUnityのメッセージに一致するメソッド |

`RAW174`・`RAW175` では、Unity のアセンブリを参照していなくても、`[Serializable]` を付けた型を除外します。
保存先のフィールドや Unity 固有の演算子・メッセージを判定するには、該当する Unity の型を参照できる必要があります。

`RAW170` は、公開範囲、`[SerializeField]`・`[SerializeReference]` の指定、要素の型を調べます。
staticフィールドや `[NonSerialized]` の付いたフィールド、通常のプロパティは引き続き検査します。
通常の `object` とnullの比較や、Unityのメッセージと名前だけが同じメソッドも検査対象です。

## クラス・データ型・メンバー

| ID | 既定 | 対象 | 検査内容 |
| --- | --- | --- | --- |
| RAW101 | Error | テストを除く | 1クラスの行数を制限。既定の上限は350行 |
| RAW102 | Error | テストを除く | class／structのフィールドをprivateに限定。.NET 6以降が対象。定数と構造体の配置互換が必要な宣言は除外 |
| RAW110 | Error | テストを除く | structの等値性を実装する場合、`Equals(object)`、`Equals(T)`、`GetHashCode()`、`==`、`!=` の実装を揃える |
| RAW111 | Error | テストを除く | 具体的な処理を持たないデータ型に `ToString()` のオーバーライドを要求 |
| RAW120A | Disabled | テストを除く | 定数を除くprivateフィールド名を `fieldName` 形式に限定。個別修正は先頭の `_` を除くだけで規則を満たせる場合のみ |
| RAW120B | Disabled | テストを除く | 定数を除くprivateフィールド名を `_fieldName` 形式に限定。個別修正は先頭に `_` を付けるだけで規則を満たせる場合のみ |
| RAW120C | Error | テストを除く | `RAW120A` と `RAW120B` がともに有効な場合、生成コードと抑制された箇所を除き、ファイル内の最初の対象フィールドで1件だけ報告 |
| RAW130 | Error | テストを除く | 同じ型の手書きpartial class宣言数を制限。既定の上限は4個 |
| RAW140 | Error | テストを除く | IDisposable／IAsyncDisposable実装クラスの通常メソッドからの、明示的な `Dispose`／`DisposeAsync` 呼出しを検出。.NET 6以降が対象 |
| RAW141 | Error | テストを除く | IDisposable実装クラスの通常メソッドで、IDisposable型のローカル変数に `using` を要求。.NET 6以降が対象 |
| RAW150 | Error | テストを除く | トップレベルのclass／struct宣言を1ファイルに1つまでに制限。recordは別規則で扱う |
| RAW151 | Error | テストを除く | recordだけを宣言するファイルでは、トップレベルのrecordを1つまでに制限 |
| RAW152 | Error | テストを除く | class／structと同じファイルに宣言したrecordの、別ファイルからの参照を検出 |
| RAW153 | Error | テストを除く | 実行可能なC#プロジェクトで最上位レベルのステートメントを禁止し、明示的な `Main` メソッドを要求 |
| RAW160 | Warning | テストを除く | public asyncメソッドがEnumerable系の型を返す場合に、`IAsyncEnumerable` の利用を提案。.NET 6以降が対象 |
| RAW170 | Warning | テストを除く | コレクションのフィールドにはreadonly、プロパティにはget-onlyを提案。C# 9以降で `System.Runtime.CompilerServices.IsExternalInit` を参照できる場合はinit-onlyも提案 |
| RAW171 | Warning | テストを除く | 別名を含む `DateTime` の型名を検出し、用途に合う日時型を提案。.NET 8以降が対象 |
| RAW172 | Warning | テストを除く | `DllImport` の使用を検出し、`LibraryImport` の利用を提案。.NET 10以降が対象 |
| RAW173 | Warning | テストを除く | Union型の宣言と、引数・戻り値・変数などに型名を明示した箇所を検出 |
| RAW174 | Warning | テストを除く | 参照の共有が不要な小さな不変クラスに `readonly struct` を提案（C# 7.2以降） |
| RAW175 | Warning | テストを除く | 小さな不変のレコードクラスに `readonly record struct` を提案（C# 10以降） |
| RAW177 | Warning | テストを除く | ローカル変数への格納や引数の受け渡しで回避できるボックス化を検出 |

RAW120A・RAW120B・RAW612 の名前変更では、別のファイルにある参照も含めて変更箇所を確認してください。反射や文字列による参照はすべて追跡できるとは限りません。設定の競合時や、保存対象・生成コード・`nameof` などに影響する場合は候補を出しません。
メソッドやインデクサーが `CallerArgumentExpression` で変更対象の名前を含む式を受け取る場合も、すべての参照を含めて改名を見送ります。

`RAW120A` と `RAW120B` は選択式です。[privateフィールドの命名方式](../guides/configuration.md#privateフィールドの命名方式を選ぶ)を参照してください。
クラスの行数とpartial宣言数は[独自設定](../guides/configuration.md#行数などの上限を変更する)で変更できます。

`RAW153` は、ファイル名にかかわらず、最初の最上位レベルの文の先頭に1件だけ報告します。
`global using` や型宣言、スクリプトは対象外です。既存の型に `Main` を追加するだけでは、ファイル直下の文は残ります。
[起動処理を Main に移す](../guides/installation.md#起動処理を-main-に移す)際は、引数、非同期処理、終了コードに合う宣言を選んでください。

`RAW172` は、`LibraryImportAttribute` を参照できるプロジェクトで検査します。
変更する場合は、partial宣言、unsafeの許可、文字列マーシャリング、呼出し規約などの互換性を確認してください。自動修正は提供していません。

`RAW173` は、C# 15の `union` 宣言や、別名・参照先を含むUnion型の使用を検査します。
通常の `Union` という名前の型や、LINQの `Union()` は対象外です。

例えば `union OrderId(int, string);` では、整数を格納するときにボックス化し、整数として取り出すときにアンボックス化します。
また `default(OrderId)` では、どちらのケースにも値がありません。
未設定の扱いが明確になるよう、用途ごとに引数の型を分けたり、専用の型を定義したりすることを検討してください。
参照型だけの場合や格納方法を確認できない独自実装には、ボックス化を前提としないメッセージを表示します。

`RAW174` は `internal` または `private` の `sealed class` が対象です。
例えば、開始行と終了行を保持する型を繰り返し生成して `List<T>` に追加する場合、値型にすると要素ごとの割り当てを減らせます。
範囲内かどうかを調べるだけのメソッドがあっても候補になります。

```csharp
internal readonly struct LineRange
{
    public LineRange(int start, int end)
    {
        Start = start;
        End = end;
    }

    public int Start
    {
        get;
    }

    public int End
    {
        get;
    }

    public bool Contains(int line) => Start <= line && line <= End;
}
```

[推定サイズの上限](../guides/configuration.md#行数などの上限を変更する)は既定で16バイトです。
可変コレクションを保持する型、参照の同一性や `null` に依存する型、生成時に値を検証する型などには提案しません。
Unity向けでは、`[Serializable]` を付けた型や `[SerializeReference]` の参照先など、保存に使う型を除外します。
保存対象外の一時データには `readonly struct` を検討してください。

変更前に、コピーの負荷やボックス化、`default` で全フィールドが既定値になったときの動作を確認してください。
Unity以外で値による等値性が必要な場合は、言語と参照環境が対応していれば `readonly record struct` も選択肢です。

`RAW175` は、`internal` または `private` の `sealed record` と `sealed record class` が対象です。
例えば `internal sealed record Position(float X, float Y);` は次のように変更できます。

```csharp
internal readonly record struct Position(float X, float Y);
```

位置指定のプロパティを初期化後に書き換えられないよう、`readonly` を付けます。
[推定サイズの上限](../guides/configuration.md#行数などの上限を変更する)は `RAW174MaxEstimatedStructSize`（既定16バイト）です。
通常のクラスに対する提案と別に、[`.editorconfig`](../guides/configuration.md#診断の重大度を指定する) で `dotnet_diagnostic.RAW175.severity = none` と指定すれば、この規則だけを無効にできます。
`System.Runtime.CompilerServices.IsExternalInit` を参照できない場合や、独自の等値性・コピー処理がある場合は提案しません。

値型にすると代入時にデータがコピーされ、配列の各要素は `null` ではなく `default(Position)` で初期化されます。
Unity向けでは、`[Serializable]` を付けた型や `[SerializeReference]` の参照先など、保存形式に影響する型を除外します。
保存対象外の一時データでも、C# 9以前の環境では `record struct` を提案しません。

`RAW177` は、値型から `object` やインターフェース型などへ変換する式を検査します。
例えば、同じ種類の値だけを扱うなら、`List<object>` の代わりに要素型を指定します。

```csharp
var values = new List<int>();
foreach (int number in numbers)
{
    values.Add(number);
}
```

ローカル変数、一次元配列、`List<T>` が対象です。異なる型の値が混在する場合や、
格納先を外部に渡すなど、型を変更してよいか判断できない場合は報告しません。
メソッド呼び出しでは、明示的なキャストを外すことで値型のまま渡せる場合に提案します。
他の引数や戻り値の型が変わる場合は対象外です。
変更前に、両方のオーバーロードで処理内容が同じか確認してください。

`UnityEngine.Debug.Log(object)` のように受け渡しに変換が必要な呼び出しは対象外です。
`UnityEngine.Object` の派生型から `object` への変換は、そもそもボックス化ではありません。

## XMLコメント

この検査を使う場合は、[導入手順](../guides/installation.md#coreを追加する)に沿って `GenerateDocumentationFile` を有効にしてください。

| ID | 既定 | 対象 | 検査内容 |
| --- | --- | --- | --- |
| RAW201 | Error | テストも含む | 型・メソッドに `summary` を要求 |
| RAW202 | Error | テストも含む | `summary` 本文に日本語を要求 |
| RAW203 | Error | テストも含む | 戻り値があるメソッドに `returns` を要求 |

コメントには、呼出し側が知る必要のある役割や戻り値を記載してください。

## 警告の抑制・作業コメント・例外処理

| ID | 既定 | 対象 | 検査内容 |
| --- | --- | --- | --- |
| RAW301 | Error | 設定ファイル | 許可していない診断IDの `NoWarn` への追加を検出 |
| RAW310 | Error | テストを除く | `SuppressMessage` に `Justification` を要求 |
| RAW311 | Error | テストを除く | `SuppressMessage` の直前に「抑制理由」を含むコメントを要求 |
| RAW320 | Error | テストも含む | `TODO`／`FIXME`／`FYI` の後に日本語の理由を要求 |
| RAW321 | Error | テストも含む | `NotImplementedException` の使用箇所に、対応内容を示す作業コメントを要求 |
| RAW322 | Error | テストも含む | `#if FALSE` などの直前に `TODO`／`FIXME` コメントを要求。不足時は `#` から条件の末尾までを示す |
| RAW330 | Warning | テストも含む | catch内の `throw;` による再スローを検出 |
| RAW331 | Error | テストも含む | `Exception` の直接throwを検出 |
| RAW332 | Error | テストも含む | catchで受け取った変数を `throw ex;` の形式で再スローする処理を検出 |
| RAW333 | Error | テストも含む | catch内で式を伴うthrowを検出 |
| RAW334 | Error | テストも含む | `#pragma warning disable` による抑制を検出 |
| RAW340 | Error | テストも含む | null検証で例外を直接throwする代わりに、`ArgumentNullException.ThrowIfNull` を要求。.NET 6以降が対象。単純な参照型引数の検査だけ `nameof` を保って個別に修正。スタックトレースの違いは適用前に確認 |
| RAW341 | Error | テストも含む | 利用可能な対象フレームワークで、`ArgumentException.ThrowIfNullOrEmpty`／`ThrowIfNullOrWhiteSpace` を要求 |
| RAW342 | Error | テストも含む | 利用可能な対象フレームワークで、`ArgumentOutOfRangeException.ThrowIf*` による引数検証を要求 |

同じコードに複数の規則が適用される場合があります。たとえば `throw ex;` は、例外変数の再スローとcatch内のthrowの両方に該当します。
必要な例外の扱いは[特定の宣言だけを例外にする](../guides/configuration.md#特定の宣言だけを例外にする)を参照してください。

## コメント・空白・式・制御構造

| ID | 既定 | 対象 | 検査内容 |
| --- | --- | --- | --- |
| RAW401 | Error | テストも含む | 通常のコメントの直前に空行を1行要求。空行数の指定が属性の規則と競合する場合は修正しない |
| RAW402 | Error | テストも含む | ブロック開始直後のコメントの前に空行を置かない。連続空行もまとめて削除 |
| RAW410 | Warning | テストを除く | `const` の使用を検出し、宣言方法の見直しを提案 |
| RAW411 | Warning | テストを除く | Task／ValueTaskをawaitする際に、`ConfigureAwait(...)` の明示を要求 |
| RAW420 | Error | テストも含む | `var` を、型が自明な場合や匿名型などに限定 |
| RAW421 | Error | テストも含む | プリミティブ型を推論する `var` を検出。boolと型付き静的メンバーによる初期化は除外 |
| RAW430 | Error | テストも含む | メンバー間と属性リストの空行を検査。修正ではメンバー間を1行、属性間と宣言の直前を0行に統一 |
| RAW431 | Error | テストも含む | 実行ブロック内の連続した空行を検出。文字列・コメント・無効コード内は除外。修正では空行を1行残し、RAW402 が有効なブロック直後のコメント前ではすべて削除 |
| RAW432 | Error | テストも含む | 複数行の初期化子やブロック形式のラムダで終わる文と、次の文の間に空行を1行要求。修正では不足する空行だけを補う |
| RAW440 | Error | テストも含む | `while (true)` を検出 |
| RAW441 | Error | テストも含む | `for`・`foreach`・`while` の本体に波括弧を要求。複数行の本体は先頭のトークンに報告。修正はブロックの追加で宣言の範囲が変わらない場合に限定 |
| RAW442 | Error | テストも含む | `if`・`else if`・`else` の各分岐に波括弧を要求。複数行の本体は先頭のトークンに報告。修正では `else if` と `else` の対応を維持 |
| RAW443 | Error | テストも含む | for文の条件省略、または定数trueの条件を検出 |
| RAW444 | Error | テストも含む | if／else-if／whileの定数falseの条件を検出 |
| RAW450 | Error | テストも含む | else-ifが3つ以上続く場合にswitch文への変更を要求。C# 8以降ではswitch式も提案 |
| RAW451 | Warning | テストも含む | `>`／`>=` を検出し、小さい値を左側に置く比較を提案 |
| RAW452 | Error | テストも含む | ブロックの開き波括弧を次の行に置く。メソッドの仮引数リストを折り返し、制約句を挟まずに本体が続く場合だけ `){` とする |
| RAW453 | Warning | テストも含む | 条件部に直接記述した文字列リテラル・補間文字列を検出 |
| RAW454 | Error | テストも含む | 空白に使われているタブ文字を検出。修正では字下げに `tab_width`、数値の `indent_size`、ホスト設定の順でタブ幅を適用。三項演算子の桁が動く箇所は除外 |
| RAW455 | Error | テストも含む | 三項演算子の条件数が閾値以上になると診断。既定の閾値は5 |
| RAW456 | Error | テストも含む | 三項演算子の条件式末尾・`?`・真の場合の式の先頭を同じ行に置き、`?` と `:` の桁を揃える。修正では入れ子をまとめ、設定した全角幅の合計を切り上げて整列。コメントや指示行を損なう場合は除外 |
| RAW457 | Error | テストも含む | 同じ行のC#トークン間にある、2つ以上の連続スペースを検出。修正では半角スペースだけの区間を1個に統一し、カンマ直前と RAW452 で連結する箇所では削除 |
| RAW458 | Error | テストも含む | 代入・二項演算子・ラムダなどの前後に、同じ行ではスペースを1つ要求。修正は改行やコメントをまたがず、対象の演算子の両側をまとめて調整 |
| RAW459 | Error | テストも含む | カンマの直前はスペースなし、同じ行の次の要素との間はスペース1つとする。修正では末尾カンマ後の閉じ区切りや配列ランクを維持 |
| RAW460 | Error | テストも含む | nullとの `==`／`!=` 比較を検出し、言語バージョンと比較対象の型に合う判定方法を提案 |
| RAW461 | Error | テストも含む | 文字列比較に `StringComparison`、`StringComparer`、`CultureInfo` などの比較方法を要求 |
| RAW462 | Warning | テストも含む | 関係パターンの `>`／`>=` を検出し、小さい値を左側に置く比較を提案 |
| RAW463 | Warning | テストも含む | 論理パターンで `and` と `or` が混在するとき、条件のまとまりを括弧で明示するよう提案。修正では `or` 直下の `and` 全体を囲み、RAW464 の上限を超える場合は除外 |
| RAW464 | Warning | テストも含む | 論理パターンで条件をまとめる括弧が2段を超えたら、条件を3層以内に整理するよう提案 |
| RAW465 | Error | テストも含む | 同じ変数を異なる定数と比較する排他的な `if` 文が3つ以上続く場合に、`switch` への変更を要求 |
| RAW466 | Warning | テストも含む | ガード節を除く独立した `if` 文が3つ以上続く場合に、条件の整理や処理の共通化を提案 |
| RAW467 | Error | テストも含む | 最後の引数が複数行の初期化子やラムダ本体で終わり、同じ行に `)` が続く場合、外側のオブジェクト初期化子の `{` を `)` の直後に置く |
| RAW468 | Error | テストも含む | メソッド呼び出しで1行にまとめられる引数の折り返しを検出。長い1行に改行を要求しない |
| RAW469 | Error | テストも含む | メソッド宣言で1行にまとめられる仮引数の折り返しを検出。長い1行に改行を要求しない |

同じ `var` に RAW420 と RAW421 の両方が出ても、明示型に変更する操作は1件です。
修正候補は、変数の型、型変換、呼び出し先が変わらないと確認できる場合に限り、宣言ごとに提示します。匿名型を含む場合は修正しません。

`RAW430` では、メソッド・コンストラクター・プロパティの終端と次のメンバーの間に空行を1行要求します。
連続する属性リストの間、および最後の属性と宣言の間には空行を置きません。コメントやプリプロセッサー指示の内部は空行として数えません。

`RAW432` は、同じブロック、同じ `switch` セクション、またはトップレベルで隣り合う文を検査します。
ローカル変数の宣言、代入、呼び出しが対象です。最後の引数が複数行の初期化子やブロック形式のラムダなら、戻り値を変数に受ける場合も空行を入れます。
引数を折り返しただけの場合や、ラムダの後に別の引数やメソッドチェーンが続く場合は不要です。

```csharp
int[] scores =
{
    75, 90, 82
};

Array.Sort(scores);
Array.Reverse(scores);
```

行末コメントは前の文に残し、次の文に付く独立したコメント群の前に空行を入れます。
同じ空行の不足を `RAW401` が報告する場合は重複して報告しません。空白だけの行も空行と数え、連続する空行は `RAW431` に任せます。
指示行や無効コードをまたぐ箇所は検査しません。

C# 10 以前の通常の補間文字列（`$"..."`）では、補間式内で改行できないため RAW441・442・452・456 の対象外です。
逐語的補間文字列（`$@"..."`）や C# 11 以降の補間式は検査します。

`RAW452` では、メソッド宣言の `(` と `)` が別の行にあるときだけ、`)` の直後に空白を入れずに `{` を置きます。
仮引数の数や宣言の長さは問いません。属性や戻り値の型だけを改行した場合や、`)` の後に `where` 制約がある場合は、`{` を次の行に置きます。
コンストラクター、ローカル関数、ラムダ式、制御文でも `{` は次の行です。オブジェクト初期化子は対象外です。

```csharp
public static int Area(int width, int height)
{
    return width * height;
}

public static decimal CalculatePackageVolume(
    decimal insideWidth, decimal insideHeight, decimal insideDepth, decimal paddingThickness, int packageCount){
    decimal padding = 2 * paddingThickness;
    return (insideWidth + padding) * (insideHeight + padding) * (insideDepth + padding) * packageCount;
}
```

`CalculatePackageVolume` はメソッド名から `)` までが130桁、仮引数から `)` までは107桁です。[RAW469](#raw469-メソッド宣言の折り返し) の既定値では `(` の直後で折り返せます。

連結の修正では、`)` と `{` の間の空白・改行・字下げだけを削除します。間にコメントや指示行がある場合は連結しません。
RAW452 が有効な箇所では、RAW454・RAW457 でタブや連続スペースを修正しても `){` になります。

標準の空白整形は、仮引数の折り返しに応じて `{` の位置を切り替えません。
併用する場合は `dotnet format whitespace` の後に RAW452 の修正を適用し、再実行で差分がないことを確認してください。

```powershell
dotnet format whitespace MyProject.csproj --no-restore
dotnet format analyzers MyProject.csproj --no-restore --diagnostics RAW452 --severity error
dotnet format analyzers MyProject.csproj --no-restore --diagnostics RAW452 --severity error --verify-no-changes
```

`RAW456` は、入れ子でもそれぞれの `?` の真下に対応する `:` を揃えます。
同じ行の三項演算子を改行したときは、後続の式で `?` が移動した分だけ、揃っていた `:` の字下げも調整します。
全角1文字は既定で半角2文字分です。[全角文字の幅](../guides/configuration.md#三項演算子の整列と引数の折り返しに使う文字幅)を変更できます。

`RAW460` は、参照型の `value != null` に対し、C# 7・8では `!(value is null)`、C# 9以降では `value is not null` を提案します。
C# 7で型パラメーターが参照型と確定しない場合は、`object.ReferenceEquals(value, null)` を使った判定を案内します。
修正操作は C# 7 以降で組み込みの参照型比較と確認できた場合に限り、個別に提示します。
独自の等値演算子や暗黙変換、`dynamic`、ポインター、式ツリーなどは修正しません。

`RAW461` による `Contains` の検査は、`string.Contains(string, StringComparison)` を参照できるプロジェクトが対象です。

`RAW451` の修正では、`count >= 10` を `10 <= count` のように書き換えます。
組み込みの数値比較のうち、定数・通常のローカル変数・値渡し引数で、左右を入れ替えても変換が変わらない場合だけが対象です。
メソッドの呼び出しやプロパティの取得など、評価順が結果に影響し得る式は修正しません。
`IQueryable` のクエリ構文など、比較が式ツリーに記録される場合も診断だけを行います。

`RAW462` は、`is`、`switch` 文・式の関係パターンを検査します。通常の二項比較は `RAW451` が検査します。

| 検出例（`n` は `int`） | 書き換え例 |
| --- | --- |
| `n is > 20` | `20 < n` |
| `n is >= 20 and < 80` | `20 <= n && n < 80` |
| `n is >= 80 or < 20` | `n < 20 \|\| 80 <= n` |

関係パターンの右辺には定数が必要です。変数を右辺に置くときは通常の比較式を使ってください。
入力がメソッド呼び出しやプロパティの場合は、繰り返し評価しないようローカル変数に受けてください。
例えば `ReadValue() is >= 20 and < 80` で戻り値が `object` の場合は、次のように型とnullの判定も残します。

```csharp
object? value = ReadValue();
return value is int n && 20 <= n && n < 80;
```

`RAW463` は `and` と `or` の優先順位に頼っている箇所を検査します。
例えば `n is not 0 and < 20 or 99` は `n is (not 0 and < 20) or 99` と書くと、意味を変えずに条件のまとまりを示せます。
式全体だけを括弧で囲んでも、内側のまとまりは明示されません。`&&` や `||` は対象外です。

`RAW464` は、条件全体を第1層とし、条件をまとめる括弧に入るたびに1層と数えます。
`n is not 0 and (10 or (20 or < 5))` は3層で許可します。
`n is not 0 and (10 or (20 or (30 or < 5)))` は4層のため、`(30 or < 5)` の開き括弧に警告します。
この例は `n is not 0 and (10 or 20 or 30 or < 5)` とまとめられます。
括弧を外すと意味が変わる場合は、条件の一部を別の判定に分けてください。

`RAW465` は、同じ階層に並ぶ `else` のない `if` 文を、先頭を含めて数えます。
2つまでは許可し、3つ以上なら先頭の `if` に1件報告します。空行やコメントは数に影響しません。
`else if` の個数を数える `RAW450` とは別の規則です。

例えば、`code` が整数の引数で、`result` に初期値がある場合を考えます。

```csharp
if (code == 1)
{
    result = 10;
}

if (2 == code)
{
    result = 20;
}

if (code is 3)
{
    result = 30;
}
```

処理を振り分ける場合は `switch` 文にまとめてください。
C# 8以降で同じ変数に値を代入するだけなら、次のように `switch` 式も使えます。
どの条件にも一致しないときは元の値を残します。

```csharp
result = code switch
{
    1 => 10,
    2 => 20,
    3 => 30,
    _ => result,
};
```

整数型・列挙型のローカル変数と値渡しの引数が対象です。
プロパティの再評価や比較対象の書き換えで結果が変わり得る場合、同じ値の比較が重複する場合は報告しません。
条件成立時に `return`、`throw`、`continue` などで必ず後続の判定を抜ける場合は、そこで数え直します。
一部の経路やラムダ式の中にだけ `return` があっても、後続の判定に進める場合は数えます。

`RAW466` は、同じブロックや同じ `switch` セクションで、`else` のない `if` 文が3つ以上続くと、
先頭の `if` に連続数を示します。空行やコメントでは区切らず、入れ子の中は別に数えます。
通常の文、`else` や `else if` を伴う文、ガード節、`RAW465` の対象区間を挟むと、そこで数え直します。

例えば、次の3つの条件は同時に成立することがあります。

```csharp
if (user.IsAdministrator)
{
    EnableAdministratorMenu();
}

if (user.IsDeveloper)
{
    EnableDeveloperMenu();
}

if (user.IsTester)
{
    EnableTestMenu();
}
```

`else if` や `switch` で処理を1つに絞ると、複数の権限を持つ利用者に必要なメニューが表示されません。
条件の評価順を変えず、該当する処理をすべて実行できるようにしたうえで、共通化を検討してください。

ガード節かどうかは、条件が成立したときに必ず後続の判定を抜けるかで判断します。
例えば、次の `if` 文はログを記録した後に必ず終了するため、連続数に含めません。

```csharp
if (!user.IsActive)
{
    LogInactiveUser(user);
    return;
}
```

`throw`、`yield break`、外側のループの `continue` や `break` などで必ず後続の判定を抜ける場合も同様です。
一部の経路でしか終了しない場合や、`await` や `yield return` の後に次の判定に進める場合は数えます。

`RAW467` は、`new(...)` と `new T(...)` の最後の引数が、複数行の初期化子やブロック形式のラムダで終わる場合に適用します。
最後の引数を閉じる `}` と同じ行に `)` が続くときだけ、`)` と外側の `{` の間のスペース・タブ・改行・字下げをまとめて削除し、`}){` に揃えます。
内側の初期化子の前や、ラムダの `=>` の後にある改行は残します。

```csharp
Layer layer = new(new Brush
{
    Color = "blue"
}){
    Opacity = 80
};
```

引数を折り返しただけの場合、内側の初期化子やラムダ本体が1行の場合、式形式のラムダは対象外です。
括弧の間にコメントや指示行、無効コードがある場合も連結しません。
`RAW467` が検査する区間では、`RAW431`・`RAW454`・`RAW457` は空白を重複して報告しません。`RAW452` は初期化子には適用しません。

標準の空白整形を併用する場合は、最後に `RAW467` を適用してください。
`csharp_new_line_before_open_brace = all` の設定で再び `dotnet format whitespace` を実行すると、外側の `{` は次の行に戻ります。

```powershell
dotnet format whitespace MyProject.csproj --no-restore
dotnet format analyzers MyProject.csproj --no-restore --diagnostics RAW467 --severity error
```

### RAW468 メソッド呼び出しの折り返し

RAW468 は、すでに折り返しているメソッド呼び出しを、次の順に検査します。
[基準値](../guides/configuration.md#行数などの上限を変更する)は既定で64桁です。行の長さや1行に並べる引数の個数に上限はありません。

1. メソッド名の先頭から `)` までが基準値以下なら、呼び出しを1行にまとめます。
2. 先頭の引数から `)` までなら収まる場合は、`(` の直後だけで折り返します。
3. どちらも収まらない場合は、隣り合う引数行をつないで末尾の `,` または `)` までが収まる箇所だけを示します。

例えば `await ledger.Save<T>(key, amount);` では、`Save<T>(key, amount)` の幅を数えます。
字下げ、呼び出し元、後続のチェーン、セミコロンは含めません。引数の区切りはカンマと半角スペース1つで数えます。

次の例では、引数部分だけで65桁になります。引数の先頭2行をまとめると43桁に収まります。

```csharp
// 修正前
RecordSale(
    storeCode, orderDate,
    productId, unitPrice,
    itemCount, taxAmount);

// 修正後
RecordSale(
    storeCode, orderDate, productId, unitPrice,
    itemCount, taxAmount);
```

隣り合う引数行を個別に修正するときは、選んだ境界だけを結合します。一括修正では結合後の幅を使って次の行を判定します。
コメントや指示行をまたいで改行を取り除いたり、ラムダや文字列などの引数内部を1行にまとめたりはしません。

### RAW469 メソッド宣言の折り返し

RAW469 は、折り返しているメソッド宣言を次の順に検査します。
[基準値](../guides/configuration.md#行数などの上限を変更する)は既定で128桁です。長い1行を折り返す必要はありません。

1. メソッド名の先頭から `)` までが基準値以下なら、メソッド名と仮引数を1行にまとめます。
2. 先頭の仮引数から `)` までなら収まる場合は、`(` の直後だけで折り返します。
3. どちらも収まらない場合は、隣り合う仮引数行をつないで末尾の `,` または `)` までが収まる箇所だけを示します。

型パラメーターと、仮引数の属性、修飾子、型、名前、既定値を含め、区切りはカンマと半角スペース1つで数えます。
字下げ、メソッドの属性や修飾子、戻り値型、`where` 制約、`{`・`=>`・`;` は含めません。
式形式のメソッドや本体のない宣言も検査します。コンストラクター、ローカル関数、ラムダ式は対象外です。

```csharp
// 修正前
public static int Area(
    int width,
    int height){
    return width * height;
}

// 修正後
public static int Area(int width, int height)
{
    return width * height;
}
```

隣り合う行の個別修正では選んだ改行だけを取り除き、一括修正では結合後の幅で次の行を判定します。
コメントや指示行をまたいで結合したり、複数行の既定値を1行にまとめたりはしません。

RAW452 が有効なら、RAW469 の修正後に仮引数の折り返しが残り、直後に本体が続く場合は `){` とし、それ以外は `{` を次の行に置きます。
宣言を1行にまとめられる場合は、RAW469 の修正で波括弧も整うため、RAW452 で波括弧の連結を求めません。
RAW452 が無効なら波括弧の位置は変えません。RAW469 が無効なら、RAW452 は仮引数の折り返しを変えずに波括弧だけを整えます。

## 非同期処理・命名

`RAW601`・`RAW610`・`RAW611` は、解析対象の環境にかかわらず、名前を変更できないoverrideとインターフェースの実装を除外します。
同名でも実装契約に含まれないオーバーロードは検査します。

| ID | 既定 | 対象 | 検査内容 |
| --- | --- | --- | --- |
| RAW501 | Error | テストを除く | `lock` 文を検出し、用途に応じた排他制御・借用方法の検討を促す。.NET 8以降が対象 |
| RAW510 | Error | テストを除く | Task／ValueTaskを返すメソッドの最終引数に、既定値付きのCancellationTokenを要求。overrideと明示的なインターフェース実装は対象外 |
| RAW511 | Error | テストを除く | Task／ValueTask の破棄代入と await しない単独呼び出しを検出。`_` という変数への保存は除外 |
| RAW601 | Error | テストを除く | asyncメソッド名に `Async` 接尾辞を要求 |
| RAW610 | Warning | テストを除く | unsafeを扱うメソッド名に `Unsafe` 接尾辞を提案 |
| RAW611 | Warning | テストを除く | asyncかつunsafeを扱うメソッド名に `UnsafeAsync` 接尾辞を提案 |
| RAW612 | Warning | テストを除く | 変数名のアンダースコアを検出。選択済みのprivateフィールド命名規則は優先。個別修正は通常のローカル変数を `item_count` から `itemCount` のように変更する場合に限定 |
| RAW613 | Warning | テストを除く | メソッド名のアンダースコアを検出 |
| RAW614 | Warning | テストを除く | 引数名のアンダースコアを検出 |
| RAW615 | Warning | テストを除く | enum名に `E` 接頭辞を提案 |
| RAW616 | Error | テストを除く | interface名に `I` 接頭辞を要求 |
| RAW617 | Error | テストを除く | class／struct／interface／record／enum名をPascalCaseに限定 |

エントリーポイントに選ばれた `Main` は、引数や名前を変更すると起動できなくなるため、RAW510・RAW601・RAW610・RAW611 の対象外です。
ライブラリ内の `Main` や起動クラスに選ばれなかった型の `Main` は通常どおり検査します。

`RAW510` は、インターフェースの暗黙実装では引数の追加や並べ替えを求めません。
末尾に `CancellationToken` がある場合は、実装契約を変えずに指定できる既定値を検査します。

`RAW501` は、共有資源の扱いを見直し、用途に合う排他制御や借用方法を検討するための規則です。
同期・非同期の別、保護するデータの範囲、資源の所有者や借用期間に応じて方法を選択してください。

用途に応じて、次のような方法を検討してください。

| 用途の例 | 選択肢の例 | 検討する点 |
| --- | --- | --- |
| カウンターなど単一値の更新 | [`Interlocked.Increment`、`Interlocked.Exchange`](https://learn.microsoft.com/dotnet/api/system.threading.interlocked) | 個々の操作は不可分ですが、複数の操作全体を保護するものではありません |
| 同期処理の一定範囲の排他 | .NET 9以降の [`System.Threading.Lock.EnterScope()`](https://learn.microsoft.com/dotnet/api/system.threading.lock) と `using` | 取得と解放を同じスレッドで行い、排他区間内で `await` しません |
| 非同期処理の排他や同時実行数の制限 | [`SemaphoreSlim.WaitAsync` と `Release`](https://learn.microsoft.com/dotnet/api/system.threading.semaphoreslim) | 許可数を用途に合わせ、待機に成功した分を `finally` で解放します |
| 処理単位でのバッファの借用 | [`MemoryPool<T>.Rent` と `IMemoryOwner<T>`](https://learn.microsoft.com/dotnet/standard/memory-and-spans/memory-t-usage-guidelines) | 利用を終えてから返却し、返却後はバッファにアクセスしません |

借用は資源の所有者と利用期間を管理する方法です。借りた資源を複数の処理で共有する場合は、別途同期を検討してください。

## リリース情報

診断ID・カテゴリ・既定値のリリース記録は、[Core の Shipped](../../src/ReArtWord.CSharp.SourceCodeQuality.Core.Analyzers/AnalyzerReleases.Shipped.md)にあります。
設定方法は[検査を設定する](../guides/configuration.md)、実装を変更する場合は[ルールを開発する](../development/rules.md)を参照してください。
