# 変更履歴

## 未リリース

- Prefab モードのプレビューを Mold 単位にした。Mold ルートの「表示入力」で全 `IViewBindable` の入力を一覧し、プレビュー表示をトグルで切り替える。入力が None・初期値のままの部品は、何も変えず元の表示のままにする。
- 元の Prefab を編集すると、プレビューの複製が自動で描き直されるようにした（元の階層のシリアライズ内容が変わったときだけ）。Prefab の保存（Auto Save を含む）ではプレビューをオフにせず、保存後に描き直す。
- Inspector の「表示入力」を部品ごとに開閉できるようにし、入力が無いときは「表示入力 (0)」だけを示す。Inspector の並びは 表示入力 → 部品 → Factory → Mold。部品は「クラス名」のプルダウンと同じ行に参照先のスクリプト表示を並べ、中はインターフェイスの列挙だけにした。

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
