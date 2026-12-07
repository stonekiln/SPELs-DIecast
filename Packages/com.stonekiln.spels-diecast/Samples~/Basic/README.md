# Basic サンプル

スコープ（`LifetimeObject`）、イベント（`EventPort`）、Mold（`Factory`）を1つずつ使う最小の例です。シーンを再生すると、Console に `Hello, SPELs-DIecast` が出ます。

| ファイル | 役割 |
|---|---|
| `HelloSpawner` | シーンに置く。Hello Mold から個体を生成する（`Factory`） |
| `HelloLifetime` | Hello Mold のスコープ型（`MoldMetadata` で選ぶ DI スコープ）。受け取る引数の型を `[MoldArgument]` で宣言する |
| `HelloEvents` | イベントメッセージ（`GreetEvent`）とその DI 登録 |
| `HelloGreeter` | スコープ内でイベントを購読・発行する。生成時の引数（`Greeting`）を受け取る |

## 手順

1. Package Manager の SPELs-DIecast で、Samples の Basic を Import する。
2. Mold を置くフォルダ（既定は `Assets/SPELs-DIecast/Prefabs`。変更方法はパッケージの README を参照）に `Samples/Hello.prefab` を作る。
   - 子の GameObject を1つ作り、`HelloGreeter` を付ける。
   - ルートの GameObject に `MoldMetadata` が付く（再生の直前の事前生成でも付く）ので、Inspector のスコープ型で `HelloLifetime` を選ぶ。
3. シーンに空の GameObject を作り、`HelloSpawner` を付けて保存する。
4. 再生する。Mold の事前生成は再生の直前に自動で行われる。
