# Mold を作る・テストする

[English](../en/Authoring.md)

1.4.0 で足した、Mold を書くための API と画面の説明です。実行時の使い方は [Contract.md](Contract.md) を参照してください。

## コードから Mold を作る・直す

`DIecast.Editor.MoldAuthoring` は Edit Mode 専用です。部品の追加、参照の設定、事前生成までを 1 回の保存で行い、途中で失敗したときは何も保存しません。Prefab の YAML を書く代わりに使えます。

```csharp
string path = MoldAuthoring.Create("UI/Popup", typeof(PopupLifetime), root =>
{
    var view = new GameObject("View");
    view.transform.SetParent(root.transform, false);
    var label = view.AddComponent<TextMesh>();
    var popup = root.AddComponent<Popup>();
    MoldAuthoring.SetReference(popup, "label", label);
});
```

| 操作 | 内容 |
|---|---|
| `Create(moldPath, scopeType, build)` | Mold を新しく作り、資産パスを返す。同じパスに Prefab があれば `SPELS0120`。`scopeType` が `null` ならスコープ型は未設定 |
| `Edit(moldPath, edit)` | ある Mold を直す。無ければ `SPELS0121` |
| `Plan(moldPath, scopeType, build)` | 何も保存せず、起こる変更と止まる理由（`MoldPlan`）を返す。`build` は実際に呼ぶので、Project や開いているシーンを変える処理は書かない |
| `SetReference(component, field, target)` | シリアライズされた参照を設定する。項目が無い、型が合わないときは `SPELS0122`（Unity は黙って `null` にする） |

`moldPath` は、Mold フォルダからのパス（拡張子なし）です。Project ウィンドウの **Assets > Create > SPELs-DIecast > Mold** でも、空の Mold を作れます。部品のクラスは、1 ファイルに 1 クラスで Assets の中に置いてください。そうでない部品は Prefab に保存できません（`SPELS0123`）。

## Lifetime のスクリプトを生成する

`MoldAuthoring.GenerateScripts(moldPath, options)` は、Mold の Lifetime のクラスを **1 回だけ**書き出し、コンパイルの後でスコープ型に設定して事前生成します。生成したファイルは利用者のコードで、SPELs-DIecast は後から書き換えません。同じ名前のファイルや型があれば、何も書かずに `SPELS0124` で止まります。

| `MoldScriptOptions` | 指定しないとき |
|---|---|
| `ClassName` | Prefab の名前 + `Lifetime` |
| `Folder` | **Project Settings > SPELs-DIecast** の値（既定 `Assets/DIecastScripts`）。`{name}` は Prefab の名前 |
| `Namespace` | 同じく設定の値。空なら名前空間を付けない |
| `ArgumentTypes` | 引数なし。指定した型に `[MoldArgument]` を付ける |
| `WithEvents` | `false`。`true` ならイベントと Installer のファイルも作る |
| `ExistingScopeType` | 指定すると、ファイルを作らずにこの型を設定する |

画面のある Unity では、コンパイルの後に自動で設定します。画面なし（`-batchmode`）では、次の起動の **Rebuild** か `MoldAuthoring.ApplyPendingScripts()` で設定します。Inspector の **Generate script...** と、Mold catalog ウィンドウからも呼べます。

## Mold catalog ウィンドウ

**SPELs-DIecast > Mold catalog** で開きます。

- **Molds**: Mold の一覧と状態（スコープ型が未設定、コンパイル待ち、型が見つからないなど）。作成、検査、再生成、スクリプトの生成ができます。名前の合う型が見つかった Mold は、まとめて設定できます。行を開くと、部品の登録が自動か手書きかと、同じ型が 2 つ以上あって自動登録しない型が出ます（Inspector にも出ます）。
- **Runtime**: Play 中のスコープの木と、プールごとの使用中・待機中の数。

同じ内容は `DIecast.Lifetimes.LifetimeStatistics.Describe()`（文字列）と `DescribeJson()`（JSON）でも読めます。Editor と Development Build だけで数えます。

## ルートをスコープにする

`MoldMetadata` の Inspector の **Use root as scope** を on にすると、`Factory` で生成した個体は、ルートの GameObject にスコープが付きます。off（既定）では、スコープ用の GameObject を作り、その下に個体を置きます。シーンに置いた Mold は、どちらの設定でもルートがスコープです。

| | off（既定） | on |
|---|---|---|
| 生成される階層 | 親の Lifetime の下にスコープ、その下に個体 | 生成元の表示親の下に個体だけ |
| 診断ウィンドウの名前 | スコープ型の名前 | 個体の名前 |
| 生成元の表示親の子 | 増えない | 末尾に `[SPELs-DIecast] Spawn Holder` が 1 つ付く（個体の兄弟の番号は変わらない） |

on のときは、個体の Transform を親にたどる処理や、階層を名前で探す処理を確認してください。表示親の子を全部壊すと置き場も壊れ、次の生成で作り直します。壊した同じフレームに生成すると、新しい個体も一緒に片付くので、生成元の使用を End で終えてください。全 Mold をまとめて on にするメニューは **SPELs-DIecast > Use the root as the scope in all Molds** です。

## テストで生成する

`DIecast.Testing` アセンブリは、PlayMode のテストから Mold を生成して終わらせる最小の道具です。テスト以外のビルドには含まれません。

使う前に、`Packages/manifest.json` にパッケージを書き足します。これがないと、アセンブリがコンパイルされません。

```json
"testables": ["com.stonekiln.spels-diecast"]
```

テストの asmdef では、参照に `DIecast.Testing` を足します。asmdef を使わないプロジェクト（`Editor` フォルダのテスト）からは、そのまま使えます（1.5.0 から）。ゲーム本体（`Editor` フォルダでも asmdef でもないコード）から使うと、コンパイルエラー `SPELS0127` になります。テストの補助は Player のビルドに含まれないためです。

```csharp
using var host = new MoldTestHost(builder => builder.RegisterEvent<HitEvent>());
using var hits = new EventRecorder<HitEvent>(host.Resolve<EventPort<HitEvent>>());

SpawnedMold target = host.Spawn(targetPrefab, new TargetOrder(3));
target.Resolve<Target>().Damage(3);

Assert.AreEqual(1, hits.Events.Count);
target.End();
```

`register` には、Mold が親から受け取るサービスを登録します。Mold がさらに別の Mold を生成する場合は、`MoldTestHost.WithCatalog(catalog, register)` で作り、そのシーンの生成されたカタログ（`Catalog_*.asset`）を `ScriptableObject` として渡してください。`Dispose` で、親と生成した個体をまとめて破棄します。

## Mold を作らずに部品を試す

`ComponentTestHost` は、コードで組んだ GameObject の部品を、1つの個体として使い回します（1.5.0 から）。引数は `Begin` で渡し、`End`（または部品が発行する EndRequest）で使用を終えます。`PooledFactory` で返して借り直したときと同じ順で、部品が呼ばれます。

```csharp
using var host = new ComponentTestHost(cardObject, builder => builder.RegisterEventHub<CardEventHub>());
host.Begin(firstSkill);
host.End();
host.Begin(secondSkill);
Assert.AreEqual(LifecycleState.Active, host.State);
```

SPELs のインターフェイスを持つ部品は自動で登録します。それ以外の部品は `register` で登録してください。Factory を持つ部品は扱えないので、`MoldTestHost` を使います。

## コードから事前生成する

`MoldAuthoring.RebuildOpenScenes()` は、メニューの **Rebuild open scenes** と同じです。Build Settings にないシーンを `BuildPipeline.BuildPlayer` に渡すときは、先に `MoldAuthoring.PrepareBuild(scenePaths)` を呼びます。

## AI エージェント向けの指示ファイル

**Project Settings > SPELs-DIecast** の AI support を on にし、**Context file**（例: `AGENTS.md`）を指定すると、ファイルの中の次の 2 行の間に、Mold の一覧（名前、スコープ型、引数）を書きます。印が無いファイルには何も書きません。

```
<!-- spels:begin -->
<!-- spels:end -->
```

事前生成のたびと、**SPELs-DIecast > Update AI context file**、`MoldBatch.Export` で更新します。
