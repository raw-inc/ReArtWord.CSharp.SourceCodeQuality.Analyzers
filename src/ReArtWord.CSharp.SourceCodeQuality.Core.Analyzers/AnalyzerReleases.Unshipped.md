; 次のリリースで追加・変更・削除する診断規則。
; 独自設定: TargetArchitecture（Default／Unity）でコンパイルごとに解析対象を指定できます。
; RAW170・RAW460: Unity指定時は、Unityが保存するフィールドとUnityEngine.Objectの演算子によるnull比較を除外します。
; RAW601・RAW610・RAW611: インターフェース実装とoverrideを除外し、Unity指定時はUnityのメッセージも除外します。
; RAW501: タイトルとメッセージを、用途に応じた排他制御・借用方法の検討を促す表現に揃え、特定APIを必須としない案内と例示に統一します。
; RAW111: static classを検査対象から除外します。
; RAW442: 波括弧付きのelse ifを許可し、各分岐の本体で波括弧を省略した場合に検出します。
; RAW101・RAW130・RAW455: XMLコメント内の上限値を無視します。
; RAW301: XMLコメント内のRAW301AllowedNoWarnIdsを許可IDへ追加しません。
; RAW301: XMLコメント内のNoWarn要素や診断IDを検査対象から除外します。
; 独自設定はXMLとして読み取り、XMLが不正なファイルやDTDを含むファイルを無視します。

; RAW461: string.Contains(string, StringComparison) を参照できない環境では、Containsを診断しません。
; RAW170・RAW450・RAW460: 解析対象の言語バージョン、参照先、比較対象の型に合う修正案を示します。
; RAW510: インターフェースの暗黙実装では引数の追加や並べ替えを求めません。

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
RAW463 | 可読性 | Warning | andとorが混在する論理パターンで、括弧のないandのまとまりを検出します。
