; 次のリリースで追加・変更・削除する診断規則。
; 独自設定: TargetArchitecture（Default／Unity）でコンパイルごとに解析対象を指定できます。
; RAW170・RAW460: Unity指定時は、Unityが保存するフィールドとUnityEngine.Objectの演算子によるnull比較を除外します。
; RAW601・RAW610・RAW611: インターフェース実装とoverrideを除外し、Unity指定時はUnityのメッセージも除外します。
; RAW456: 全角文字の表示幅を考慮して三項演算子の桁を比較します。RAW456FullWidthCharacterWidthの既定値は2です。
; RAW301: XMLコメント内のNoWarn要素や診断IDを検査対象から除外します。
; RAW170・RAW450・RAW460: 解析対象の言語バージョン、参照先、比較対象の型に合う修正案を示します。
; RAW456: C# 10以前の通常の補間文字列では、補間式内の三項演算子を整列の検査から除外します。
; RAW510: インターフェースの暗黙実装では引数の追加や並べ替えを求めません。

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
RAW173 | 設計 | Warning | Union型の宣言と使用を検出し、既定値の扱いが明確な設計を推奨します。
RAW462 | 可読性 | Warning | 関係パターンの > と >= に対し、小さい値を左に置く比較を提案します。
RAW463 | 可読性 | Warning | andとorが混在する論理パターンで、括弧のないandのまとまりを検出します。
RAW464 | 可読性 | Warning | 論理パターンで括弧のネストが2段を超えた箇所を検出します。
