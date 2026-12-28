# 画面なしの事前生成・検査・出力

[English](../en/Batch.md)

画面のメニューと `-executeMethod` は、同じ処理を通ります。CI や、画面を見られないツール（AI エージェントなど）向けです。

## コマンド

```
Unity -batchmode -nographics -projectPath . -executeMethod DIecast.Editor.MoldBatch.Validate -spelsReport Logs/spels.json
```

| メソッド | メニュー | すること |
|---|---|---|
| `DIecast.Editor.MoldBatch.Rebuild` | SPELs-DIecast > Rebuild open scenes（開いているシーンだけ） | 全 Mold と、ビルドに入る全シーンの事前生成 |
| `DIecast.Editor.MoldBatch.Validate` | SPELs-DIecast > Validate Molds | 何も変えずに検査する |
| `DIecast.Editor.MoldBatch.Export` | SPELs-DIecast > Export AI description | Mold とシーンの一覧と中身を書き出す（`ai.enabled` が必要） |

## 終了コード

| コード | 意味 |
|---:|---|
| 0 | 成功（検査は誤りなし） |
| 2 | 検査で誤りが見つかった |
| 3 | 処理そのものが例外で終わった |

1 は使いません。Unity 自身がコンパイルエラーなどで使うためです。メソッドが自分で終了するので、`-quit` は付けないでください。

## 検査の結果

`-spelsReport <パス>` を付けると、結果を JSON で書きます。相対パスは、プロジェクトのルートから見た場所です。

```json
{
  "schemaVersion": 1,
  "kind": "validation",
  "packageVersion": "1.3.0",
  "ok": false,
  "errorCount": 1,
  "infoCount": 0,
  "checked": ["Assets/DIecastMolds/Recipes/Shot.prefab"],
  "findings": [
    { "id": "SPELS0004", "severity": "error", "asset": "...", "component": "...", "message": "...", "next": "...", "url": "..." }
  ]
}
```

`next` は次にすること、`url` は解説ページです。参照が空（`SPELS0113`）と、スコープ型が未設定の Mold（`SPELS0004`）は情報扱いで、誤りには数えません。スコープ型が要るのは、Factory で生成するかシーンに置く Mold だけで、その使い方があれば誤りになります。参照先が消えた Missing（`SPELS0112`）は誤りです。

検査は、登録の漏れ（`Register` に書き忘れた部品）を静的には見つけません。実行して、`SPELS0025` や、注入に失敗した場所を示す `SPELS0111` で確認してください。

## AI 向けの出力

**Project Settings > SPELs-DIecast** か `ProjectSettings/SPELs-DIecast.json` で有効にします。既定は off で、off の間はファイルを作りません。

```json
{ "ai.enabled": true, "ai.exportOnBake": false, "ai.outputRoot": "Assets/SPELs-DIecast/Generated/ai" }
```

- `index.json` が一覧、`molds/*.json` と `scenes/*.json` が中身です。文字列の値は長さだけを出し、日時は入れません。元の資産が変わったかは `sourceHash` で分かります。
- `ai.exportOnBake` を on にすると、事前生成のたびに書き出します。
- **SPELs-DIecast > Export AI docs** は、この文書と AI エージェント向けの雛形を、`<ai.outputRoot>/docs` へコピーします。パッケージの中身は `Library` の下にあって、場所が版で変わるためです。

## 生成先を変える

生成物（カタログ）の置き場所は、`generatedRoot`（既定 `Assets/SPELs-DIecast/Generated`）で変えられます。**Project Settings > SPELs-DIecast** で変えると、既存のカタログを GUID を保ったまま移します。移せないものがある場合は、何も変えずに理由を出します。
