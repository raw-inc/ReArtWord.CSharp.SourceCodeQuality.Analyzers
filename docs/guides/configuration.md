# 検査を設定する

[ドキュメント一覧](../README.md) · [導入する](installation.md) · [困ったとき](troubleshooting.md)

診断の有効・無効と重大度は `.editorconfig`、行数上限などの独自設定は `.props` または `.csproj` に記述します。

| 設定する内容 | 記述する場所 |
| --- | --- |
| 診断の有効・無効、エラー・警告の指定 | `.editorconfig` |
| privateフィールドの命名方式 | `.editorconfig` の `RAW120A`／`RAW120B` |
| XMLコメントをコンパイラーに解析させる設定 | `.props`／`.csproj` の `GenerateDocumentationFile` |
| クラスの行数、partial宣言数、三項演算子の条件数 | `Directory.Build.props` または `.csproj` |
| `RAW174`・`RAW175` に共通の[値型の推定サイズの上限](#行数などの上限を変更する) | `Directory.Build.props` または `.csproj` の `RAW174MaxEstimatedStructSize` |
| [メソッド呼び出しと宣言の折り返しの基準値](#行数などの上限を変更する) | `Directory.Build.props` または `.csproj` の `RAW468InvocationWrapThreshold`・`RAW469DeclarationWrapThreshold` |
| 三項演算子の整列と引数の折り返しに使う全角文字の幅 | `Directory.Build.props` または `.csproj` の `RAW456FullWidthCharacterWidth` |
| `NoWarn` に指定できる診断ID | `Directory.Build.props` または `.csproj` |
| Unity向けの判定 | `Directory.Build.props` または `.csproj` の `TargetArchitecture` |
| 特定の宣言でのみ必要な例外 | 理由を記載した `SuppressMessage` |

## 診断の重大度を指定する

利用先リポジトリの `.editorconfig` に記述してください。

```editorconfig
root = true

[*.cs]
dotnet_diagnostic.RAW101.severity = error
dotnet_diagnostic.RAW173.severity = warning
dotnet_diagnostic.RAW177.severity = warning
dotnet_diagnostic.RAW451.severity = warning
dotnet_diagnostic.RAW465.severity = error
dotnet_diagnostic.RAW466.severity = warning
dotnet_diagnostic.RAW467.severity = error
dotnet_diagnostic.RAW468.severity = error
dotnet_diagnostic.RAW469.severity = error
dotnet_diagnostic.RAW120A.severity = none
dotnet_diagnostic.RAW120B.severity = none
```

| 値 | 動作 |
| --- | --- |
| `error` | エラーとして報告 |
| `warning` | 警告として報告。`-warnaserror` 使用時はビルドエラー |
| `suggestion` | IDEで提案として表示 |
| `silent` | 非表示の診断として扱う |
| `none` | 無効にする |
| `default` | アナライザーが定める既定値に戻す |

既定値は[ルール一覧](../README.md#利用する)の各ページに記載しています。
フォルダーやファイルを限定したい場合は、`.editorconfig` のセクションを分けてください。
ボックス化の検査（`RAW177`）は、クラスやレコードに値型への変更を提案する規則とは個別に設定できます。
`RAW465` を無効にしても、その対象となる排他的な `if` 文の並びを `RAW466` が代わりに報告することはありません。
`RAW467` を無効にすると、外側の初期化子の直前でも `RAW431`・`RAW454`・`RAW457` がそれぞれの設定に従って空行・タブ・連続スペースを検査します。
メソッド呼び出し（`RAW468`）と宣言（`RAW469`）の折り返しは、有効・無効、重大度、基準値を別々に指定できます。
既存の `.editorconfig` に追記する場合は、すでにある設定との重複を確認してください。

## privateフィールドの命名方式を選ぶ

`RAW120A` は `fieldName`、`RAW120B` は `_fieldName` を要求します。どちらも既定では無効です。
使用する場合は一方を有効にしてください。次は `_fieldName` を採用する例です。

```editorconfig
[*.cs]
dotnet_diagnostic.RAW120A.severity = none
dotnet_diagnostic.RAW120B.severity = error
```

対象は定数を除くprivateフィールドです。アクセス修飾子を省略したprivateフィールドや、static・readonlyフィールドも含みます。
両方を有効にすると、`RAW120C` がファイルごとに最初の対象フィールドで設定の競合を1件だけ報告します。この場合は名前を変更せず、一方の規則を `none` にしてください。

専用規則を有効にしたprivateフィールドには、一般のアンダースコア禁止規則 `RAW612` を重ねて適用しません。
たとえば `_count` は `RAW120B` に適合し、`_count_value` は `RAW120B` で検出します。
ローカル変数、private以外のフィールド、定数には `RAW612` を適用します。
専用規則をどちらも無効にした場合も、`RAW612` 自体は有効です。

## 行数などの上限を変更する

利用先の `Directory.Build.props` に、値と読み取り対象ファイルを指定してください。
既存ファイルがある場合は、必要な要素をそのファイルへ追加してください。

```xml
<Project>
  <PropertyGroup>
    <GenerateDocumentationFile>true</GenerateDocumentationFile>
    <RAW101MaxClassLineCount>350</RAW101MaxClassLineCount>
    <RAW130MaxPartialClassDeclarationCount>4</RAW130MaxPartialClassDeclarationCount>
    <RAW174MaxEstimatedStructSize>16</RAW174MaxEstimatedStructSize>
    <RAW455TernaryConditionCountThreshold>5</RAW455TernaryConditionCountThreshold>
    <RAW456FullWidthCharacterWidth>2</RAW456FullWidthCharacterWidth>
    <RAW468InvocationWrapThreshold>64</RAW468InvocationWrapThreshold>
    <RAW469DeclarationWrapThreshold>128</RAW469DeclarationWrapThreshold>
    <RAW301AllowedNoWarnIds>CS1591;CA1707</RAW301AllowedNoWarnIds>
  </PropertyGroup>
  <ItemGroup>
    <AdditionalFiles Include="$(MSBuildThisFileDirectory)Directory.Build.props" />
    <AdditionalFiles Include="$(MSBuildProjectFullPath)" />
  </ItemGroup>
</Project>
```

| 設定名 | 既定値 | 意味 |
| --- | --- | --- |
| `RAW101MaxClassLineCount` | `350` | 1クラスに許容する行数 |
| `RAW130MaxPartialClassDeclarationCount` | `4` | 同じ型の手書きpartial class宣言数の上限 |
| `RAW174MaxEstimatedStructSize` | `16` | 値型への変更を提案する場合の推定サイズの上限（バイト単位の正の整数） |
| `RAW455TernaryConditionCountThreshold` | `5` | 三項演算子の条件数がこの値以上になると診断 |
| `RAW456FullWidthCharacterWidth` | `2` | RAW456・RAW468・RAW469で全角1文字を半角何文字分として扱うか。正の小数も指定可能 |
| `RAW468InvocationWrapThreshold` | `64` | [メソッド呼び出しの折り返し](../rules/core.md#raw468-メソッド呼び出しの折り返し)を省ける幅。半角文字の桁数で指定 |
| `RAW469DeclarationWrapThreshold` | `128` | [メソッド宣言の折り返し](../rules/core.md#raw469-メソッド宣言の折り返し)を省ける幅。半角文字の桁数で指定 |
| `RAW301AllowedNoWarnIds` | `CS1591;CA1707` | `NoWarn` に指定できる診断ID。セミコロン区切り |

独自設定は、`AdditionalFiles` に登録した `.props` と `.csproj` のプロパティ要素から読み取ります。
設定ファイルにはDTDを含まない正しいXMLを使用してください。
共通の `.props` とプロジェクト別の `.csproj` の両方に有効な数値がある場合は、`.csproj` の値を優先します。
`.csproj` が不正な値なら `.props`、そこにも有効な値がなければ既定値を使います。行数・宣言数・条件数と、呼び出し・宣言の折り返しの基準値には正の整数を指定してください。

MSBuildの条件式やプロパティ参照は評価せず、ファイルに書かれた値を読み取ります。
設定値は直接記述し、同じ設定を複数の条件付き `PropertyGroup` に分けないでください。
`RAW301AllowedNoWarnIds` は、既定の許可IDと各ファイルに記述したIDを合わせて使用します。

値型のサイズは、インスタンスフィールドの配置と境界を揃えるための空き領域を含めて見積もります。
参照型は参照先の大きさを含めず、x86・ARMでは4バイト、x64・ARM64・Any CPUでは8バイトとして計算します。
上限と同じ大きさの型も候補です。大きさを見積もれない場合は提案しません。

## 三項演算子の整列と引数の折り返しに使う文字幅

全角1文字を半角1.5文字分として扱う場合は、`PropertyGroup` に次の設定を追加してください。小数点には `.` を使います。

```xml
<RAW456FullWidthCharacterWidth>1.5</RAW456FullWidthCharacterWidth>
```

`RAW456` は行頭から各記号の直前までの幅を合計し、最後に1回だけ端数を切り上げます。
`RAW468` と `RAW469` も、1行にまとめたときの幅を合計してから端数を切り上げます。
設定値が `1.5` なら全角1文字は2桁、2文字は3桁、3文字は5桁です。
Unicode 17.0の東アジアの文字幅がWideまたはFullwidthの文字に設定値を適用し、それ以外は1文字1桁として数えます。

## Unity向けに設定する

`TargetArchitecture` は、Coreの各規則がコンパイルごとに参照する設定です。指定は任意です。

| 値 | 動作 |
| --- | --- |
| `Default`（既定） | 各規則の通常の判定を使用 |
| `Unity` | 対象フレームワークや定義シンボルにかかわらず、解析対象をUnityとして扱う |

値の前後の空白は無視し、大文字と小文字は区別しません。
`Unity` を指定しても、一般のC#コードに対する検査や診断の重大度は変わりません。

Unityプロジェクトのルートに、次の `Directory.Build.props` を置いてください。
既存のファイルがある場合は、`PropertyGroup` に `TargetArchitecture` を追加してください。

```xml
<Project>
  <PropertyGroup>
    <TargetArchitecture>Unity</TargetArchitecture>
  </PropertyGroup>
</Project>
```

Unityでスクリプトをコンパイルする場合は、生成された `.csproj` を編集せず、`Assets/csc.rsp` に次の行を追加してください。

```text
-additionalfile:Directory.Build.props
```

MSBuildを使う場合は、[上の例](#行数などの上限を変更する)と同じように `.props` と `.csproj` を `AdditionalFiles` に登録してください。
`.csproj` の値を優先し、未指定、空欄、未定義の値なら `.props` の値を使います。どちらにも有効な値がなければ `Default` になります。
共通設定が `Unity` でも、個別の `.csproj` で `<TargetArchitecture>Default</TargetArchitecture>` と指定すれば通常の判定に戻せます。

## 特定の宣言だけを例外にする

規則が適用できない事情がある場合は、`SuppressMessage` に理由を記載してください。
次は、外部仕様に合わせて定数を維持する例です。

```csharp
// 抑制理由: 外部仕様で値が固定されている識別子です。
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "可読性",
    "RAW410",
    Justification = "外部仕様で値が固定されている識別子です。")]
private const int ProtocolVersion = 1;
```

Coreは `Justification` を `RAW310`、直前の理由コメントを `RAW311` で検査します。
`#pragma warning disable` は `RAW334`、許可していない `NoWarn` の追加は `RAW301` の対象です。
プロジェクト全体で採用しない規則は、個別の例外を増やす前に `.editorconfig` で設定してください。
