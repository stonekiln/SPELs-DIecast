# 変更履歴

## 未リリース

- Prefab モードのプレビューを Mold 単位にした。Mold ルートの「表示入力」で全 `IViewBindable` の入力を一覧し、全部まとめてプレビューできる。
- プレビューの複製と元の Prefab の値の差分を一覧し、選んだ項目だけを元の Prefab へ反映できるようにした（1回の Undo で戻せる）。元では Injection や update を動かさず、複製の値を写すだけで、子や部品の増減、複製の中だけの参照は反映せず理由を示す。
- 元の Prefab を編集すると、プレビューの複製が自動で描き直されるようにした（元の階層のシリアライズ内容が変わったときだけ）。

## 0.1.0

- AetherAlmachina の SPELs-DIecast をパッケージとして切り出した最初の版。
- アセンブリを `DIecast.Runtime` と `DIecast.Editor` に分けた。
- Mold を置くフォルダを `ProjectSettings/SPELs-DIecast.json` と Project Settings で変えられるようにした（既定 `Assets/SPELs-DIecast/Prefabs`）。
- 生成物（シーンごとのカタログ）の場所を `Assets/SPELs-DIecast/Generated` に固定した。
- Samples に Basic を追加した。
- `record` と `init` に必要な `IsExternalInit` を `DIecast.Runtime` で定義した（パッケージ化で、ゲーム側の定義が見えなくなったため）。
- Mold を置くフォルダが無くても Play やビルドを止めないようにした（導入直後は必ず無いため）。
- link.xml の `assembly` 要素が重複して出力されていたのを直した。
- MIT ライセンスを追加した。
