# SPELs-DIecast

![SPELs-DIecast: Scopes, Prefabs, Events, Lifetimes](branding/cover.png)

VContainer の DI と R3 のイベントの上に、個体ごとのスコープ・Prefab の事前生成・型付きイベント通信・使用期間とプーリングを載せた Unity 用フレームワークの、開発用リポジトリです。**使い方・概念・API は[リファレンスサイト](https://stonekiln.github.io/SPELs-DIecast_Reference/)**（[English](https://stonekiln.github.io/SPELs-DIecast_Reference/en/)）を読んでください。導入と更新の案内は、パッケージの [README](Packages/com.stonekiln.spels-diecast/README.md) にあります。

Unity 6（6000.3）以降で使えます。OpenUPM（`com.stonekiln.spels-diecast`）から導入できます。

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
3. Project ウィンドウで [`Container.prefab`](Assets/DIecastMolds/InspectorDemo/Container.prefab) を開き、ルートの `MoldMetadata` を展開します。

| 確認箇所 | 期待する表示 |
|---|---|
| 部品 → `MoldInspectorDemoSpawner` | `ILifetimeSpawner` |
| 部品 → `MoldInspectorDemoView` | `IInjectable`、`IViewUpdatable`、`IViewUpdater` |
| Factory → Mold | `MoldInspectorDemoSpawner.itemFactory` → `InspectorDemo/Item` |
| [`Item.prefab`](Assets/DIecastMolds/InspectorDemo/Item.prefab) の `MoldMetadata` | ビュー部品が1件、Factory が0件 |

項目を展開してから別のアセットを選び、同じ Prefab に戻って展開状態が保持されていることも確認できます。シーンに生成された `[SPELs-DIecast] Scene Data` には、起点の `containerFactory` → `InspectorDemo/Container` が表示されます。

Play Mode ではシーンから Container、続いて Container から Item が作られます。Hierarchy と Console の `Container / UpdateView`、`Item / UpdateView` で生成順と引数の注入を確認できます。

## リリース手順

版は SemVer で付けます。1.0.0 以降は、互換を壊す変更で major を、機能の追加で minor を、修正や表示の調整で patch を上げます。保存形式が変わる版は、CHANGELOG の先頭に「再生成が必要」と書きます。タグは OpenUPM がそのまま版にするので、`package.json` の `version` と必ず一致させ、先頭に `v` は付けません。

1. 作業ブランチで次の4か所を揃えます。
   - `Packages/com.stonekiln.spels-diecast/package.json` の `version`
   - `Packages/com.stonekiln.spels-diecast/CHANGELOG.md` の新しい節
   - パッケージ README の導入例の版
   - このファイルの「現状」
   - [リファレンスサイト](https://github.com/stonekiln/SPELs-DIecast_Reference)の導入例の版と、変更点の表（`docs/getting-started.md`、`docs/api-and-changelog.md`。メッセージや API の説明が変わるときは、該当ページも）
2. PR を作り、`main` へ統合します。
3. 統合したコミットに、注釈付きタグを打って push します。クラウドのセッションはタグを push できないので、所有者が PC で行います。
   ```
   git fetch origin main && git tag -a <版> -m "SPELs-DIecast <版>" <統合したコミット> && git push origin <版>
   ```
4. タグを打つまでの間は、README の導入例の版が存在しません。統合の直後に打ってください。
5. OpenUPM は、タグを検出して自動でビルドします（15〜30 分）。パッケージページの README は、タグではなく、OpenUPM の登録（`readme`）が指すブランチのパッケージ README（`Packages/com.stonekiln.spels-diecast/README.md`）を、数時間おきに取り込んで表示します。README は日本語と英語の両方を持つので、変えるときは両方を直します。<https://openupm.com/packages/com.stonekiln.spels-diecast/> の版の履歴とビルドの問題で、公開されたことを確認します。
6. 導入を確認します。別の Unity プロジェクトで、Package Manager の My Registries に新しい版が出ることと、manifest に `"<版>"` を書いて解決できることを確かめます。
7. 利用するプロジェクト（AetherAlmachina など）は、更新手順（パッケージ README の「更新する」）で版を上げます。

公開済みのタグと OpenUPM の版は、動かさず、削除もしません。誤りがあったときは、次の版で直します。

## ゲーム側に残るテスト

次のテストは、利用するゲームの型に依存するため、AetherAlmachina に残ります。

- 実カードコンポーネントのプール（`PoolingComponentUnityTests`）
- ゲームのリソース更新イベント（`ResourceUsageTests`）
- ゲームのイベント Hub の登録とリンカー設定（`GameEventHubTests`）

## 現状

最新の版は 1.1.3 です。変更は[変更履歴](Packages/com.stonekiln.spels-diecast/CHANGELOG.md)、導入・更新の方法は[パッケージの README](Packages/com.stonekiln.spels-diecast/README.md)、使い方は[リファレンスサイト](https://stonekiln.github.io/SPELs-DIecast_Reference/)を参照してください。

ライセンスは MIT です（[LICENSE](LICENSE)）。
