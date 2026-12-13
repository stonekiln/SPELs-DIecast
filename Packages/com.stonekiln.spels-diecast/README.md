# SPELs-DIecast

> 使い方・概念・各機能・API と移行の説明は、**[リファレンスサイト](https://stonekiln.github.io/SPELs-DIecast_Reference/)が主**です（[English](https://stonekiln.github.io/SPELs-DIecast_Reference/en/)）。この README は、導入と更新の案内です。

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

### OpenUPM から導入する（標準）

`Packages/manifest.json` に、OpenUPM のレジストリと依存の宣言を足します。VContainer と R3 も OpenUPM から入るので、同じレジストリで足ります（パッケージの依存は、プロジェクト側のレジストリ設定がないと解決されません）。

```json
{
  "dependencies": {
    "com.stonekiln.spels-diecast": "1.1.2"
  },
  "scopedRegistries": [
    {
      "name": "OpenUPM",
      "url": "https://package.openupm.com",
      "scopes": [
        "com.stonekiln",
        "org.nuget",
        "jp.hadashikick.vcontainer",
        "com.cysharp"
      ]
    }
  ]
}
```

Unity エディターからは、Edit > Project Settings > Package Manager の Scoped Registries に、同じ内容（`com.stonekiln` を含む4つのスコープ）を登録し、Window > Package Manager の **Packages: My Registries** から SPELs-DIecast を Install しても導入できます。

### Git URL から導入する

OpenUPM を使わずに、GitHub のタグを直接参照することもできます。`scopedRegistries` は、上と同じものが要ります（`com.stonekiln` のスコープは不要）。

```json
"com.stonekiln.spels-diecast": "https://github.com/stonekiln/SPELs-DIecast.git?path=/Packages/com.stonekiln.spels-diecast#1.1.2"
```

リポジトリは公開（public）なので、認証なしで解決されます。`?path=` はリポジトリ内のパッケージの場所、`#1.1.2` は版のタグです。Window > Package Manager の **+** > **Install package from git URL** に、同じ URL（`#` の後ろも含む）を貼っても導入できます。

### 参照先の選び方

利用するプロジェクトでは、**OpenUPM（版を固定して導入）を標準にしてください。**

| 参照先 | 向いている場面 | 更新のしかた |
|---|---|---|
| OpenUPM（`"1.1.2"`） | 通常の利用。版が変わらないので、再現できる。Package Manager に新しい版が表示される | Package Manager の **Update**（下の「更新する」） |
| Git URL のタグ（`#1.1.2`） | OpenUPM を使えないとき | manifest のタグを書き換える |
| Git URL の `#main` | SPELs-DIecast の開発と並行して、最新を試すとき | Package Manager の更新か、ロックの削除 |
| Git URL のコミット ID（`#b1202f9…`） | 特定のコミットに固定して不具合を再現するとき | manifest の ID を書き換える |

Git URL の `#main` は「常に最新」ではありません。Unity は Git URL の参照先を、解決した時点のコミット ID にして `Packages/packages-lock.json`（`hash`）に記録します。ロックがある間は、リモートの `main` が進んでも更新されません。

## 更新する

新しい版の内容は、先に [CHANGELOG](CHANGELOG.md) で確認してください。1.0.0 未満の変更は [0.6.1 タグの変更履歴](https://github.com/stonekiln/SPELs-DIecast/blob/0.6.1/Packages/com.stonekiln.spels-diecast/CHANGELOG.md) を参照してください。「再生成が必要」と書かれた版を越えるときは、手順の最後の再生成が要ります。

1. **OpenUPM の場合**: Window > Package Manager の **Packages: My Registries** で SPELs-DIecast を開き、新しい版があれば **Update** を押します。manifest の版と `Packages/packages-lock.json` が更新されます。manifest の版を直接書き換えてもかまいません。
2. **Git URL のタグ固定の場合**: `Packages/manifest.json` の `#` の後ろを、新しいタグに書き換えます。Unity が再解決して、`Packages/packages-lock.json` の `hash` が更新されます。
3. **Git URL の `#main` の場合**: Package Manager の SPELs-DIecast で更新します。更新が出ないときは、`Packages/packages-lock.json` の `com.stonekiln.spels-diecast` のエントリ（`hash` を含むブロック全体）を削除し、Unity に戻って再解決させます。
4. `manifest.json` と `packages-lock.json` を、まとめてコミットします。
5. 対象シーンを開いて **SPELs-DIecast > Rebuild open scenes** を実行し、シーンを保存します（[Mold の再生成](#mold-の再生成)）。

導入できる版の一覧は、OpenUPM のパッケージページ（<https://openupm.com/packages/com.stonekiln.spels-diecast/>）と、リポジトリの Tags で確認できます。公開済みの版は、動かしたり削除したりしません。修正は新しい版で出します。

R3 と VContainer を別の方法で入れている場合は、`org.nuget`・`jp.hadashikick.vcontainer`・`com.cysharp` のスコープは不要です（SPELs-DIecast 自体のための `com.stonekiln` は要ります）。アセンブリは `DIecast.Runtime`（実行時）と `DIecast.Editor`（Editor 拡張）に分かれ、どちらも `autoReferenced` なので、`Assembly-CSharp` からそのまま使えます。独自の asmdef からは、`DIecast.Runtime` を参照に足してください。

## Mold の再生成

更新で事前生成のデータが変わる版では、対象シーンを開いて **SPELs-DIecast > Rebuild open scenes** を実行し、シーンを保存してください。設定した Mold フォルダの Prefab と、開いているシーンのメタデータが更新されます。再生成が要る版は、CHANGELOG に「再生成が必要」または「再ベイクが必要」と書きます。

| 版 | 保存形式 | 再生成 |
|---|---|---|
| 0.1.0 | 2 | |
| 0.2.0、0.2.1 | 4 | 0.1.0 から更新するとき |
| 0.3.0 | 5（スコープ型と引数スロットを `MoldMetadata` が持つ） | 0.2.x から更新するとき |
| 0.5.0 | 5（変わらない） | 0.4.x から更新するとき（`FactoryType` を型名の文字列で持つため） |

0.6.1 から 1.1.2 へ（1.0.0〜1.1.1 を経由する場合も）、再生成は要りません。ただし、1.1.0 は新規生成の Mold の `Awake` の時期が変わります。1.1.2 は例外と Console のメッセージが英語になり ID が付くので、日本語の語句でメッセージを調べているテストやログの監視は、ID で調べる形に直してください（[変更履歴](CHANGELOG.md)）。

## 0.2.x から 0.3.0 への移行

`SpawnerBuilder` の `Register<TScope>()` と `RegisterPooled<TScope>(max)` は廃止しました。生成するスコープの型は、Spawner ではなく Mold の Prefab（`MoldMetadata`）が持ちます。

1. スコープ型のクラスに、受け取る引数の型を `[MoldArgument(typeof(T))]`（複数可）で宣言します。`[Mold("パス")]` を付けた `Factory` の引数（戻り値の型を除く）と集合で一致させてください。過不足は事前生成のエラーになります。引数の型は Unity がシリアライズできない型（実行時に作るデータなど）でも宣言できます。
2. 生成される Mold の Prefab を開き、ルートの `MoldMetadata` で、そのスコープ型をプルダウンから選びます。未設定の Mold を `Factory` で生成するとエラーになります。
3. `SpawnConfigure` の `builder.Register<MyScope>()` を `builder.Register()`、`builder.RegisterPooled<MyScope>(max)` を `builder.RegisterPooled(max)` に書き換えます（0.5.0 で `RegisterPooled` も廃止し、`PooledFactory` の `Inject` に変わりました。[0.5.0 の変更履歴](https://github.com/stonekiln/SPELs-DIecast/blob/0.6.1/Packages/com.stonekiln.spels-diecast/CHANGELOG.md#050) を参照）。
4. **SPELs-DIecast > Rebuild open scenes** で Mold とシーンを再生成し、差分をコミットします。

### Mold をシーンに置く

Stage のように、読み込み時から存在する Mold は、Spawner を使わずにシーンへ置けます。置いた Mold は、実行前から Scene ビューに見え、実行時はそのままの位置で Root の子スコープとして起動します。別の置いた Mold の下に置いた Mold は、最寄りの親 Mold の子スコープになります。

- スコープ型は Prefab の `MoldMetadata` で選びます。シーン側で変えることはできません。
- 引数は、置いた Mold の `MoldMetadata` の引数スロットに Inspector で入力します。すべてのスロットを埋めないと再生・ビルドが止まります。Unity がシリアライズできない型を引数に宣言した Mold は、置けません（`Factory` で生成してください）。
- 置いた Mold はプールされません。Release で破棄され、非アクティブなら起動しません。
- 置いた Mold の部品を、シーン側で追加することはできません。部品は元の Prefab に追加してください。
- カードやポインターのように、数が多くプールするものは、従来どおり `Factory` で生成します。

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
2. Mold ルートの `MoldMetadata` を開き、**View inputs**（表示入力）に並ぶ、その Mold（DI スコープ）の `IViewBindable` の入力を編集します。部品ツリーをたどる必要はありません。
3. **Preview** のトグルをオンにすると、Mold 内の全部品の描画結果が、1つの複製にまとめて Scene ビューへ出ます。入力が None・初期値のままの部品は、何も変えず元の表示のままです。1つの部品が失敗しても、他の部品は反映され、失敗した部品が一覧に出ます。
4. 入力や元の Prefab（部品、名前、有効状態、Transform など）を変えると、複製が自動で描き直されます。Prefab の保存（Auto Save を含む）の間は複製を一時的に取り除きますが、プレビューはオンのままで、保存の後に描き直します。オフにする、Prefab モードを閉じる、再生、コンパイルで、元の表示に戻ります。

シーンに置いた Mold でも、`MoldMetadata` の同じ切り替えで、置いた場所にプレビューを重ねられます。メニューの **SPELs-DIecast > Preview > Show placed Molds in open scenes** で、開いているシーンに置いた Mold すべてに同時に重ね、**Hide all previews** で外せます。引数だけで依存が解決できる部品は、置いた Mold に入力した引数の値で、実行時と同じ `source` から描きます。イベントなど引数以外の依存を持つ部品は、表示入力で描きます。重ねた複製はシーンに保存されず、保存の間は外れて保存後に描き直され、再生の前に破棄されます。

プレビューはダミーの DI で `Injection` と `Injected` を実行した後、入力欄の値を `update` に渡します。DI で受け取るゲームデータの既定値は `null` または型の既定値です。Scene に出るのは Prefab に保存されない複製で、元の Prefab は Scene ビュー上でだけ隠します。プレビュー対応の初期化や表示更新では、複製内の表示用コンポーネントを操作してください。入力欄で選んだ Sprite などの共有アセットは参照として扱います。

入力値は Mold の Editor 用データに保存され、再生成後も引数の位置・名前・型が一致すれば引き継がれます。

## 最初の一歩

Package Manager の SPELs-DIecast で Samples の **Basic** を Import し、同梱の README の手順に従ってください。スコープ、イベント、Mold を1つずつ使って、Console にあいさつを出せます。

新 Input System を使うプロジェクトでは、Action をイベントへつなぐ連携（Map の貸出・排他・優先順位・UI の貫通対策・イベント生成）も使えます（実験的）。[Documentation~/InputSystem.md](Documentation~/InputSystem.md) と、Samples の **InputSystem** を参照してください。

基本の流れは次のとおりです。

1. `LifetimeObject` を継承したクラスを作り、`Install` でイベントなどの DI を、`Register` でスコープ内の Component を登録する。
2. スコープ内の Component は `ISubscriberComponent` などを実装し、`Injection(InjectableResolver)` で依存を受け取り、`Subscribe(SubscriptionContext)` で購読する。購読は `.AddTo(context.Lifetime)` に登録する。
3. スコープのルートとなる Prefab を、Mold を置くフォルダに入れ、`MoldMetadata` の Inspector で、その Mold のスコープ型（`LifetimeObject` の派生型）を選ぶ。スコープ型は Prefab が持ち、Spawner は指定しない。
4. 生成元の MonoBehaviour に `ILifetimeSpawner` を実装し、`[Mold("論理パス")]` を付けたフィールドを宣言して、`SpawnConfigure` で `builder.Register().Inject(out factory)` する。フィールドの型は `Factory<TDelegate>`、プールするなら `PooledFactory<TDelegate>` にして `builder.Register().Inject(out factory, maxRetained: 最大保持数)` する（プールの有無は型で決まる）。`TDelegate` は `Action` / `Func<…>` の引数0〜3個で、結果が要らなければ `Action<引数…>`、要るなら `Func<引数…, 結果>` にする（例: `Factory<Func<SkillData, CardBase>>`）。型を取り違えると、`Inject` の呼び出しがコンパイルエラーになる。
5. `factory.Spawn(引数)` で個体を生成する。どちらの型も呼び出しは `Spawn` で、プールした個体は使用終了（`EndRequest`）で自分でプールへ戻る（呼び出し側は返却しない）。親がプール対象のときは、親の返却で子が先に終了し、`PooledFactory` の子は子のプールへ戻り、`Factory` の子は破棄される。親は使用のたびに `Spawn` を呼び直す。

## プロジェクトの設定

### Mold を置くフォルダ

既定は `Assets/DIecastMolds` です。変えるには、**Project Settings > SPELs-DIecast** で指定するか、`ProjectSettings/SPELs-DIecast.json` を直接書きます。

```json
{
    "prefabRoot": "Assets/MyGame/Molds"
}
```

`Assets` の下のフォルダに限ります。フォルダが無いときは、Project Settings の「Create folder...」か、設定を「Apply」するときのダイアログで、確認のうえ作れます（確認なしには作りません）。フォルダが無くても Play やビルドは止まりません（Mold を参照するのにフォルダが無いときだけ、参照ごとにエラーになります）。設定ファイルは、プロジェクトのメンバーで共有するためにコミットしてください。変えたあとは、メニューの **SPELs-DIecast > Rebuild open scenes** で開いているシーンを再生成します。

### 生成物

シーンごとの事前生成データ（カタログ）は `Assets/SPELs-DIecast/Generated` に作られます。この場所は固定です。カタログはシーンから参照されるので、**コミットしてください**。`.gitignore` で `Assets` の直下を除外している場合は、`!/Assets/SPELs-DIecast/` を足します。

### その他

- Mold の事前生成は、Prefab の変更、再コンパイル、再生の直前、ビルドの直前に自動で行われます。不備があると再生・ビルドは止まります。
- 例外と Console の警告・エラーの文章は英語だけで、`SPELS0007` のような ID と解説ページの URL が付きます。日本語の意味・原因・直し方は、Reference サイトの [errors](https://stonekiln.github.io/SPELs-DIecast_Reference/errors) にあります。Editor の Inspector と設定画面の文言も英語です。
- Enter Play Mode Settings で Disable Scene Reload を有効にしないでください（再生が止まります）。Reload Domain は任意です。
- イベントは `record` で定義します。Unity には `record` と `init` に必要な `System.Runtime.CompilerServices.IsExternalInit` が無いため、`DIecast.Runtime` が公開で定義しています。`DIecast.Runtime` を参照するアセンブリは、自前で定義する必要がありません（自前の定義が残っていても警告が出るだけです）。
- VContainer の `VContainerSettings` の Root Lifetime Scope に、SPELs-DIecast の `RootLifetimeScope` を設定しないでください。シーンのルートは、シーンのデータから SPELs-DIecast が作ります。設定されていると検証が止まります。

## ドキュメント

詳しい説明は、**[リファレンスサイト](https://stonekiln.github.io/SPELs-DIecast_Reference/)**を見てください（[Getting Started](https://stonekiln.github.io/SPELs-DIecast_Reference/getting-started)、[API・移行](https://stonekiln.github.io/SPELs-DIecast_Reference/api-and-changelog)）。AI ツール向けに、全文を1つにまとめた [llms-full.txt](https://stonekiln.github.io/SPELs-DIecast_Reference/llms-full.txt) もあります。

## 現状と制限

- テストはパッケージに含めていません。同じリポジトリの開発用 Unity プロジェクト（`Assets/Tests`）にあります。
- ライセンスは MIT です（[LICENSE.md](LICENSE.md)）。
