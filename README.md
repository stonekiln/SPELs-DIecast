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

## ゲーム側に残るテスト

次のテストは、利用するゲームの型に依存するため、AetherAlmachina に残ります。

- 実カードコンポーネントのプール（`PoolingComponentUnityTests`）
- ゲームのリソース更新イベント（`ResourceUsageTests`）
- ゲームのイベント Hub の登録とリンカー設定（`GameEventHubTests`）

## 現状

AetherAlmachina の SPELs-DIecast をパッケージにした最初の版（0.1.0）です。新規の Unity プロジェクトで、Git URL からの導入、コンパイル、EditMode テストの全通過を確認しました。ライセンスは MIT です（[LICENSE](LICENSE)）。
