# InputSystem サンプル

新 Input System の Action を、SPELs-DIecast のイベントへつなぐ最小の例です。機能の説明は [Documentation~/ja/InputSystem.md](../../Documentation~/ja/InputSystem.md) にあります。**Input System が入っているプロジェクトでだけコンパイルされます**。

> 実験的です。Unity での確認は仮想デバイスの範囲で、実機のマウス・タッチ、IL2CPP のビルドは未検証です。

| ファイル | 役割 |
|---|---|
| `SampleInput.inputactions` | Gameplay Map（Confirm: Button、Move: Value・Vector2）の定義 |
| `InputEvents` | イベントの record と DI への登録（生成される内容と同じ形を手で書いたもの） |
| `InputSampleLifetime` `InputSampleBridge` `InputSampleConsumer` | スコープ型、橋渡し、受け取る側（MonoBehaviour は Prefab に保存するので、1クラス1ファイル） |

## 手順

1. Package Manager の SPELs-DIecast で、Samples の **InputSystem** を Import する。
2. Mold を置くフォルダに `Samples/Input.prefab` を作り、ルートの `MoldMetadata` のスコープ型で `InputSampleLifetime` を選ぶ。
3. 子の GameObject に次を付ける。
   - `InputSystemHost`: Action 資産に `SampleInput.inputactions` を入れる（優先順位は Gameplay だけなので空でよい）
   - `InputMapRequester`: Maps に `Gameplay` を入れる（Gameplay を借りる）
   - `InputSampleBridge`、`InputSampleConsumer`
4. Prefab をシーンに置いて再生し、Game ビューをクリックして Enter・WASD・パッドを操作する。Console に `Confirm ...`、`Move ...` が出る。
5. 実際のゲームでは、`InputSampleConsumer` に当たる部品を、この Mold の子スコープ（Stage など）に置く。入力 Mold をシーンの親にして、Stage をその子に置くと、子スコープから同じイベントを注入できる。

## 名前空間について

このサンプルの名前空間は `DIecast.Samples.InputSample` です。`InputSystem` という名前にすると、コード中の `InputSystem.Update()` が Unity の `InputSystem` クラスでなく名前空間に解決されて、コンパイルできなくなるためです。
