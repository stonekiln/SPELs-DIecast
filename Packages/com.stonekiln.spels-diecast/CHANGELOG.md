# 変更履歴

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
