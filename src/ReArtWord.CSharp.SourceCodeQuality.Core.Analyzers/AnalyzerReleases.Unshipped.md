; 次のリリースで追加・変更・削除する診断規則。
; 独自設定: TargetArchitecture（Default／Unity）でコンパイルごとに解析対象を指定できます。
; RAW170・RAW460: Unity指定時は、Unityが保存するフィールドとUnityEngine.Objectの演算子によるnull比較を除外します。
; RAW601・RAW610・RAW611: インターフェース実装とoverrideを除外し、Unity指定時はUnityのメッセージも除外します。
; RAW501: タイトルとメッセージを、用途に応じた排他制御・借用方法の検討を促す表現に揃え、特定APIを必須としない案内と例示に統一します。
; RAW111: static classを検査対象から除外します。
; RAW442: 波括弧付きのelse ifを許可し、各分岐の本体で波括弧を省略した場合に検出します。
; RAW101・RAW130・RAW455: XMLコメント内の上限値を無視します。
; RAW456: 全角文字の表示幅を考慮して三項演算子の桁を比較します。RAW456FullWidthCharacterWidthの既定値は2です。
; RAW301: XMLコメント内のRAW301AllowedNoWarnIdsを許可IDへ追加しません。
; RAW301: XMLコメント内のNoWarn要素や診断IDを検査対象から除外します。
; 独自設定はXMLとして読み取り、XMLが不正なファイルやDTDを含むファイルを無視します。

; RAW461: string.Contains(string, StringComparison) を参照できない環境では、Containsを診断しません。
; RAW170・RAW450・RAW460: 解析対象の言語バージョン、参照先、比較対象の型に合う修正案を示します。
; RAW456: C# 10以前の通常の補間文字列では、補間式内の三項演算子を整列の検査から除外します。
; RAW510: インターフェースの暗黙実装では引数の追加や並べ替えを求めません。

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
RAW173 | 設計 | Warning | Union型の宣言と使用を検出し、既定値の扱いが明確な設計を推奨します。
RAW174 | 設計 | Warning | 小さく不変で、参照の共有が不要なクラスに読み取り専用の構造体を提案します。
RAW175 | 設計 | Warning | 小さく不変なレコードクラスに読み取り専用のレコード構造体を提案します。
RAW462 | 可読性 | Warning | 関係パターンの > と >= に対し、小さい値を左に置く比較を提案します。
RAW463 | 可読性 | Warning | andとorが混在する論理パターンで、括弧のないandのまとまりを検出します。
RAW464 | 可読性 | Warning | 論理パターンで括弧のネストが2段を超えた箇所を検出します。
