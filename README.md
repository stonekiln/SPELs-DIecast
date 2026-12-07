# SPELs-DIecast

VContainer の DI と R3 のイベントの上に、個体ごとのスコープ・Prefab の事前生成・型付きイベント通信・使用期間とプーリングを載せた Unity 用フレームワークの、開発用リポジトリです。導入方法と使い方は、パッケージの [README](Packages/com.stonekiln.spels-diecast/README.md) を読んでください。

## 構成

このリポジトリのルートは、パッケージを開発するための Unity プロジェクトです。パッケージの本体とテストは、別のフォルダに分けています。

| パス | 内容 |
|---|---|
| `Packages/com.stonekiln.spels-diecast` | パッケージの本体。Git URL で導入されるのはここだけで、テストは含まれない |
| `Assets/Tests/EditMode` | Editor テスト（アセンブリ `DIecast.Tests.Editor`） |
| `Assets/Tests/Fixtures` | テストが使う見本の型（アセンブリ `DIecast.Tests.Fixtures`。Player 向けにコンパイルされる Hub の見本） |
| `Packages/manifest.json` | 開発用プロジェクトの依存（VContainer と R3 はパッケージの依存から解決される） |

## 開発とテスト

1. Unity 6000.3.5f2 でリポジトリのルートを開く。
2. Window > General > Test Runner の EditMode で、`DIecast.Tests.Editor` のテストを実行する。コマンドラインでは次のとおり。

```
Unity -batchmode -projectPath <このリポジトリ> -runTests -testPlatform EditMode -testResults results.xml
```

テストは、パッケージの `internal` のうち `EventHubLinkerProcessor.CreateDocument` を使います。`Packages/com.stonekiln.spels-diecast/Editor/AssemblyInfo.cs` の `InternalsVisibleTo("DIecast.Tests.Editor")` は、そのためのものです。テストのアセンブリ名を変えるときは、そこも合わせてください。

### Mold Inspector の確認シーン

1. このリポジトリを Unity 6000.3.5f2 で開き、[`MoldInspectorDemo.unity`](Assets/Tests/Fixtures/MoldInspector/MoldInspectorDemo.unity) を開きます。
2. Edit Mode で **SPELs-DIecast > Rebuild open scenes** を実行し、シーンを保存します。このときシーンと Prefab の `MoldMetadata`、シーン用カタログが生成されます。
3. Project ウィンドウで [`Container.prefab`](Assets/SPELs-DIecast/Prefabs/InspectorDemo/Container.prefab) を開き、ルートの `MoldMetadata` を展開します。

| 確認箇所 | 期待する表示 |
|---|---|
| 部品 → `MoldInspectorDemoSpawner` | `ILifetimeSpawner` |
| 部品 → `MoldInspectorDemoView` | `IInjectable`、`IViewUpdatable`、`IViewUpdater` |
| Factory → Mold | `MoldInspectorDemoSpawner.itemFactory` → `InspectorDemo/Item` |
| [`Item.prefab`](Assets/SPELs-DIecast/Prefabs/InspectorDemo/Item.prefab) の `MoldMetadata` | ビュー部品が1件、Factory が0件 |

項目を展開してから別のアセットを選び、同じ Prefab に戻って展開状態が保持されていることも確認できます。シーンに生成された `[SPELs-DIecast] Scene Data` には、起点の `containerFactory` → `InspectorDemo/Container` が表示されます。

Play Mode ではシーンから Container、続いて Container から Item が作られます。Hierarchy と Console の `Container / UpdateView`、`Item / UpdateView` で生成順と引数の注入を確認できます。

## リリース手順

版は `0.<minor>.<patch>` で付けます。保存形式の変更や互換を壊す変更は minor を上げ、修正や表示の調整は patch を上げます。

1. 作業ブランチで次の4か所を揃えます。
   - `Packages/com.stonekiln.spels-diecast/package.json` の `version`
   - `Packages/com.stonekiln.spels-diecast/CHANGELOG.md` の新しい節（保存形式が変わるなら、先頭に「再生成が必要」と書く）
   - パッケージ README の導入例の `#` 以降のタグ
   - このファイルの「現状」
2. PR を作り、`main` へ統合します。
3. 統合したコミットに、注釈付きタグを打って push します（先頭に `v` は付けず、`package.json` の `version` と同じにします）。クラウドのセッションはタグを push できないので、所有者が PC で行います。
   ```
   git fetch origin main && git tag -a <版> -m "SPELs-DIecast <版>" <統合したコミット> && git push origin <版>
   ```
4. タグを打つまでの間は、README の導入例のタグが存在しません。統合の直後に打ってください。
5. 導入を確認します。`git ls-remote --tags origin` でタグが見えることと、別の Unity プロジェクトで `#<版>` の Git URL が解決できることを確かめます。
6. 利用するプロジェクト（AetherAlmachina など）は、更新手順（パッケージ README の「更新する」）で版を上げます。

公開済みのタグは動かさず、削除もしません。誤りがあったときは、次の版で直します。

## ゲーム側に残るテスト

次のテストは、利用するゲームの型に依存するため、AetherAlmachina に残ります。

- 実カードコンポーネントのプール（`PoolingComponentUnityTests`）
- ゲームのリソース更新イベント（`ResourceUsageTests`）
- ゲームのイベント Hub の登録とリンカー設定（`GameEventHubTests`）

## 現状

最新の版は 0.3.0 です（変更は[変更履歴](Packages/com.stonekiln.spels-diecast/CHANGELOG.md)）。導入・更新の方法は、パッケージの README を参照してください。

0.3.0 では、Mold をシーンに置けるようにし、事前生成形式を 5 に更新しました。`SpawnerBuilder` の `Register<TScope>()` を廃止した破壊的変更を含みます。移行手順は[パッケージの README](Packages/com.stonekiln.spels-diecast/README.md#02x-から-030-への移行)を参照してください。

0.2.0 では、MoldMetadata の Inspector をツリー表示にし、Mold の事前生成形式を 4 に更新しました。移行手順は[パッケージの README](Packages/com.stonekiln.spels-diecast/README.md#mold-の再生成)を参照してください。

初版（0.1.0）では、新規の Unity プロジェクトで Git URL からの導入、コンパイル、EditMode テストの全通過を確認しました。ライセンスは MIT です（[LICENSE](LICENSE)）。
