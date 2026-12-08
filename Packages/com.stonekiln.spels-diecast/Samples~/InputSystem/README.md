# InputSystem サンプル

新 Input System（`com.unity.inputsystem`）の Action を、SPELs-DIecast のイベント（`EventPort`）と使用期間（`UsageLifetime`）に結びつける例です。**Input System が入っているプロジェクトでだけコンパイルされます**（`versionDefines` で `com.unity.inputsystem` を検出して `DIECAST_INPUT_SYSTEM` を定義します）。入っていなければ、このサンプルは何も有効になりません。

> 実験的なサンプルです。Unity での確認は仮想デバイスの範囲で、実機のマウス・タッチ、IL2CPP のビルドは未検証です。

| ファイル | 役割 |
|---|---|
| `SampleInput.inputactions` | Gameplay Map（Confirm: Button、Move: Value・Vector2）の定義 |
| `InputEvents` | イベントの record（`ConfirmInputEvent`、`MoveInputEvent`）と DI への登録 |
| `LeaseCounter` | Map の貸出の参照カウント。Unity に依存しない |
| `InputMapLeases` | Map の貸出。資産を複製して持ち、最後の1件が返ると Disable する。Enable 直後の初期状態の通知を区別する |
| `InputActionBridge` | Action の started / performed / canceled を `EventPort` へ流す |
| `InputSampleComponents` | スコープ型（`InputSampleLifetime`）、橋渡し（`InputSampleBridge`）、受け取る側（`InputSampleConsumer`） |
| `Tests/` | 貸出の数え方、橋渡し、後始末の順序、初期通知の扱いの試験（`InputTestFixture`） |

## 考え方

- **Map の有効化は、スコープの使用期間に合わせる。** `InputSampleBridge` が `Subscribe` の中で貸出を受け、使用が終わると返します。参照カウントは `LeaseCounter` が持ちます（Input System の Enable/Disable は数えないため）。
- **購読を先に、貸出を最後に登録する。** `UsageLifetime` は登録順に解除するので、「購読解除 → Disable」の順になります。押下中の Disable は canceled を出すので、この順にしないと終了処理中の購読者へ届きます。
- **初期状態の通知は捨てる。** 押しっぱなしのまま Map を有効にすると、次の Update で started / performed が出ます。Enable の後の最初の Update が終わるまでの通知は流しません。同じ Update に届いた本物の押下も区別できない点は未確認です。
- **Interaction と連続値は Input System に任せる。** 橋渡しは位相（`InputPhase`）と、通知時点の値のコピーだけを渡します。
- **資産は複製して持つ。** 元の資産を直接 Enable すると、同じ資産を使う EventSystem の入力モジュールなどと有効状態が共有されます。

## 手順

1. Package Manager の SPELs-DIecast で、Samples の **InputSystem** を Import する（Input System が入っていること）。
2. Mold を置くフォルダに `Samples/Input.prefab` を作る。子の GameObject を1つ作り、`InputSampleBridge` と `InputSampleConsumer` を付ける。ルートの `MoldMetadata` のスコープ型で `InputSampleLifetime` を選ぶ。
3. その Prefab をシーンに置く。置いた Mold の Inspector の引数に、Import した `SampleInput.inputactions` を入れる。
4. 再生して、Game ビューをクリックして Enter・Space・WASD・パッドを操作する。Console に `Confirm ...`、`Move ...` が出る。
5. 実際のゲームでは、`InputSampleConsumer` に当たる部品を、この Mold の子スコープ（Stage など）に置く。入力 Mold をシーンの親にして、Stage をその子に置くと、子スコープから同じイベントを注入できます。

## 試験の実行

Import したあと、Test Runner の PlayMode で `DIecast.Samples.InputSystem.Tests` を実行する。Test Runner が Input System の試験の部品を使うため、プロジェクトの `manifest.json` の `testables` に `com.unity.inputsystem` が要る。

## まだ作っていないもの

- 複数の Map の優先順位（排他の貸出）と、UI の上の押下を通さないガード（クリックの貫通の対策）。詳細は計画（docs/spels-input-support-plan.md）を参照。
- `.inputactions` から record と登録コードを生成する仕組み。
- ポインタの位置が絡む入力。ホバーやクリックは EventSystem（`ObservableEventTrigger`）に任せ、この Map には入れない。

## 名前空間について

このサンプルの名前空間は `DIecast.Samples.InputSample` です。`InputSystem` という名前にすると、コード中の `InputSystem.Update()` が Unity の `InputSystem` クラスでなく名前空間に解決されて、コンパイルできなくなるためです。
