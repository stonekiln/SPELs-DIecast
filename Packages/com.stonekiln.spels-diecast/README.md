# SPELs-DIecast

VContainer の DI と R3 のイベントの上に、Unity の個体ごとのスコープ・Prefab の事前生成・型付きイベント通信・使用期間とプーリングを載せたフレームワークです。名前は Scopes、Prefabs、Events、Lifetimes の頭文字（SPEL）に由来し、「スペルズ」と読みます。DIecast は、依存性注入（DI）と、金型（die）で形を作る鋳造（cast）を合わせた名前です。

| 柱 | 名前空間 | できること |
|---|---|---|
| Scopes | `DIecast.Scopes` | 個体ごとの DI スコープ（`LifetimeObject`）と、スコープ内の Component の登録・注入 |
| Prefabs | `DIecast.Prefabs` | Prefab を Mold として事前生成し、引数付きの `Factory` で個体を作る |
| Events | `DIecast.Events` | `EventPort<T>` と `EventObject` による、スコープ内の型付きイベント通信 |
| Lifetimes | `DIecast.Lifetimes` | 使用ごとの購読の寿命（`UsageLifetime`）、使用開始・終了、プーリング |

## 要件

- Unity 6000.3 以降
- VContainer 1.18.0（`jp.hadashikick.vcontainer`）
- R3 1.3.1（`org.nuget.r3`）

ライブラリ自体は R3.Unity（`com.cysharp.r3`）を使いません。ただし、`Observable.Interval` のように Unity の時間・フレームを基準にする演算子をあなたのコードで使うなら、`com.cysharp.r3` も入れてください。

## インストール

`Packages/manifest.json` に、レジストリと依存の宣言を足します。VContainer と R3 は OpenUPM から入るので、スコープドレジストリが必要です（パッケージの依存は、プロジェクト側のレジストリ設定がないと解決されません）。

```json
{
  "dependencies": {
    "com.stonekiln.spels-diecast": "https://github.com/stonekiln/SPELs-DIecast.git?path=/Packages/com.stonekiln.spels-diecast#0.2.1"
  },
  "scopedRegistries": [
    {
      "name": "OpenUPM",
      "url": "https://package.openupm.com",
      "scopes": [
        "org.nuget",
        "jp.hadashikick.vcontainer",
        "com.cysharp"
      ]
    }
  ]
}
```

リポジトリは公開（public）なので、認証なしで解決されます。`?path=` はリポジトリ内のパッケージの場所、`#0.2.1` は版のタグです。

R3 と VContainer を別の方法で入れている場合は、`scopedRegistries` は不要です。アセンブリは `DIecast.Runtime`（実行時）と `DIecast.Editor`（Editor 拡張）に分かれ、どちらも `autoReferenced` なので、`Assembly-CSharp` からそのまま使えます。独自の asmdef からは、`DIecast.Runtime` を参照に足してください。

## Mold の再生成

0.2.0 では、MoldMetadata の Inspector をツリー表示にし、事前生成の保存形式を 4 に更新しました。0.1.0 から更新したら、対象シーンを開いて **SPELs-DIecast > Rebuild open scenes** を実行し、シーンを保存してください。設定した Mold フォルダの Prefab と、開いているシーンのメタデータが更新されます。

## 表示処理を View として定義する

`IViewBindable` を実装し、`ViewBinding.Of` で現在の値を取得する `source` と、値を UI に反映する `update` を登録します。値を2〜3個使う場合は、`source1`、`source2`、`source3` を並べます。

```csharp
public ViewBinding View => ViewBinding.Of(
    source: () => owner.Status.Resource.Cost,
    update: cost => textMeshPro.text = cost.ToString());
```

`View` の取得時はデリゲートだけを組み立て、DI された値は `source` の中で読みます。`updated` を登録した場合は、同じ使用期間の全部品の表示更新の後に呼ばれます。1つの部品には `IViewBindable` または `IViewUpdatable` のどちらかを実装します。

### Prefab モードで表示を確認する

1. **SPELs-DIecast > Rebuild open scenes** で Mold を再生成し、対象の Prefab を開きます。
2. Mold ルートの `MoldMetadata` を開き、**表示入力**に並ぶ、その Mold（DI スコープ）の `IViewBindable` の入力を編集します。部品ツリーをたどる必要はありません。
3. **プレビュー表示**をオンにすると、Mold 内の全部品の描画結果が、1つの複製にまとめて Scene ビューへ出ます。入力が None・初期値のままの部品は、何も変えず元の表示のままです。1つの部品が失敗しても、他の部品は反映され、失敗した部品が一覧に出ます。
4. 入力や元の Prefab（部品、名前、有効状態、Transform など）を変えると、複製が自動で描き直されます。Prefab の保存（Auto Save を含む）の間は複製を一時的に取り除きますが、プレビューはオンのままで、保存の後に描き直します。オフにする、Prefab モードを閉じる、再生、コンパイルで、元の表示に戻ります。

プレビューはダミーの DI で `Injection` と `Injected` を実行した後、入力欄の値を `update` に渡します。DI で受け取るゲームデータの既定値は `null` または型の既定値です。Scene に出るのは Prefab に保存されない複製で、元の Prefab は Scene ビュー上でだけ隠します。プレビュー対応の初期化や表示更新では、複製内の表示用コンポーネントを操作してください。入力欄で選んだ Sprite などの共有アセットは参照として扱います。

入力値は Mold の Editor 用データに保存され、再生成後も引数の位置・名前・型が一致すれば引き継がれます。

## 最初の一歩

Package Manager の SPELs-DIecast で Samples の **Basic** を Import し、同梱の README の手順に従ってください。スコープ、イベント、Mold を1つずつ使って、Console にあいさつを出せます。

基本の流れは次のとおりです。

1. `LifetimeObject` を継承したクラスを作り、`Install` でイベントなどの DI を、`Register` でスコープ内の Component を登録する。
2. スコープ内の Component は `ISubscriberComponent` などを実装し、`Injection(InjectableResolver)` で依存を受け取り、`Subscribe(SubscriptionContext)` で購読する。購読は `.AddTo(context.Lifetime)` に登録する。
3. スコープのルートとなる Prefab を、Mold を置くフォルダに入れ、`MoldMetadata` の Inspector で、その Mold のスコープ型（`LifetimeObject` の派生型）を選ぶ。スコープ型は Prefab が持ち、Spawner は指定しない。
4. 生成元の MonoBehaviour に `ILifetimeSpawner` を実装し、`[Mold("論理パス")]` を付けた `Factory` フィールドを宣言して、`SpawnConfigure` で `builder.Register().Inject(out factory)`（プールするなら `RegisterPooled(最大保持数)`）する。
5. `factory.Spawn(引数)` で個体を生成する。

## プロジェクトの設定

### Mold を置くフォルダ

既定は `Assets/SPELs-DIecast/Prefabs` です。変えるには、**Project Settings > SPELs-DIecast** で指定するか、`ProjectSettings/SPELs-DIecast.json` を直接書きます。

```json
{
    "prefabRoot": "Assets/MyGame/Molds"
}
```

`Assets` の下のフォルダに限ります。フォルダはパッケージが作らないので、Mold を置くときに自分で作ってください。フォルダが無くても Play やビルドは止まりません（Mold を参照するのにフォルダが無いときだけ、参照ごとにエラーになります）。設定ファイルは、プロジェクトのメンバーで共有するためにコミットしてください。変えたあとは、メニューの **SPELs-DIecast > Rebuild open scenes** で開いているシーンを再生成します。

### 生成物

シーンごとの事前生成データ（カタログ）は `Assets/SPELs-DIecast/Generated` に作られます。この場所は固定です。カタログはシーンから参照されるので、**コミットしてください**。`.gitignore` で `Assets` の直下を除外している場合は、`!/Assets/SPELs-DIecast/` を足します。

### その他

- Mold の事前生成は、Prefab の変更、再コンパイル、再生の直前、ビルドの直前に自動で行われます。不備があると再生・ビルドは止まります。
- Enter Play Mode Settings で Disable Scene Reload を有効にしないでください（再生が止まります）。Reload Domain は任意です。
- イベントは `record` で定義します。Unity には `record` と `init` に必要な `System.Runtime.CompilerServices.IsExternalInit` が無いため、`DIecast.Runtime` が公開で定義しています。`DIecast.Runtime` を参照するアセンブリは、自前で定義する必要がありません（自前の定義が残っていても警告が出るだけです）。
- VContainer の `VContainerSettings` の Root Lifetime Scope に、SPELs-DIecast の `RootLifetimeScope` を設定しないでください。シーンのルートは、シーンのデータから SPELs-DIecast が作ります。設定されていると検証が止まります。

## ドキュメント

- 名前空間の一覧と、型を置く規則: プロジェクトの `Docs/SPELs-DIecast.md`
- Mold と Factory: `Docs/MoldFactories.md`
- 使用開始・終了の順序: `Docs/Lifecycle.md`
- プーリング: `Docs/Pooling.md`

これらは現在、AetherAlmachina の `Docs` にあり、パッケージ側の `Documentation~` への移行は途中です。

## 現状と制限

- 初版（0.1.0）では、新規の Unity プロジェクトで導入・コンパイル・EditMode テストの全通過を確認しました。
- テストはパッケージに含めていません。同じリポジトリの開発用 Unity プロジェクト（`Assets/Tests`）にあります。
- ライセンスは MIT です（[LICENSE.md](LICENSE.md)）。
