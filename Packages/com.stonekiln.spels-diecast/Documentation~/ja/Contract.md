# SPELs-DIecast の契約

[English](../en/Contract.md)

**Mold** は、DI のスコープを 1 つ持つ Prefab です。`Factory` か `PooledFactory` で個体を作り、使い終わったら End を要求します。詳しい説明は [Lifecycle.md](Lifecycle.md)、[Pooling.md](Pooling.md)、[Batch.md](Batch.md) にあります。

## 1 回の使用の順番

同じスコープの全部品が、段階ごとにそろって進みます。

| 順 | 呼ばれるもの | ここですること |
|---:|---|---|
| 1 | `Injection(resolver)` | フィールドへの代入だけ |
| 2 | `resolver.Injected` に登録した処理 | 引数から状態を作る |
| 3 | `UpdateView(context)` | 今の状態を表示に写す |
| 4 | `context.UpdatedView` に登録した処理 | ほかの部品の表示に依存する処理 |
| 5 | `Subscribe(context)` | 購読し、`.AddTo(context.Lifetime)` で結び付ける |
| 6 | `context.Subscribed` に登録した処理 | 最初のイベントを送る |
| 7 | 表示 | 最初の使用だけ `Awake`、毎回 `OnEnable` |

## 終わるときの順番

子の使用の終了 → 購読の解除 → `Release`（登録と逆の順）→ 非表示 → プールへ返却、または破棄。

## 間違えやすいこと

- 1〜6 の間、新しく作った個体は非表示です。`Awake` はまだ走っていません。`Awake` で作る値を `Injection` で使わないでください。
- プールへ返すとき、引数を `default` に戻すために `Injection` がもう一度走ります。`Injected` の通知は来ません。`Injection` に代入以外を書くと、返却のときにも動きます。
- 参照型の引数は写されません。同じオブジェクトを渡した個体どうしは、中身を共有します。
- 使用ごとに変えた値は、`Release` で戻すか、`Injected` で作り直してください。`Awake` は 1 回しか走らないので、2 回目の使用では戻りません。
- `AddTo(this)` は個体の寿命、`AddTo(context.Lifetime)` は 1 回の使用の寿命です。プールする Mold では、後者を使います。
- `Container.Dispose` や `LifetimeScope.Dispose` を外から直接呼ばないでください。`LifecycleEventHub` の End か Destroy を使います。
- 使い終えた個体の参照を持ち続けないでください。プールの個体は、別の使用へ貸し出されます。

## 最小の例

テストで確認しているコード（リポジトリの `Assets/Tests/Fixtures/Recipes`）から写しています。弾の Prefab を `<prefabRoot>/Recipes/Shot.prefab` に置き、`MoldMetadata` のスコープ型に `ShotLifetime` を選んで、**SPELs-DIecast > Rebuild open scenes** を実行します。

```csharp
using System;
using DIecast.Lifetimes;
using DIecast.Prefabs;
using DIecast.Scopes;
using UnityEngine;

public sealed record ShotOrder(Vector2 Direction, float Speed);

public class Shot : MonoBehaviour, IInjectable
{
    ShotOrder order;
    LifecycleEventHub lifecycle;
    public ShotOrder Order => order;
    public void Injection(InjectableResolver resolver) => resolver.Inject(out order, out lifecycle);
    public void Finish() => lifecycle.End.OnNext(new());
}

[MoldArgument(typeof(ShotOrder))]
public class ShotLifetime : LifetimeObject
{
    protected override void Install(ContainerInstaller installer) { }
    protected override void Register(ComponentRegister register) => register.ComponentInChild<Shot>();
}

public class ShotSpawner : MonoBehaviour, ILifetimeSpawner
{
    [Mold("Recipes/Shot")] PooledFactory<Func<ShotOrder, Shot>> shots;
    public void SpawnConfigure(SpawnerBuilder builder) => builder.Register().Inject(out shots, maxRetained: 32);
    public Shot Fire(ShotOrder order) => shots.Spawn(order);
}
```

1 つのクラスを 1 ファイルにしてください（MonoBehaviour を Prefab に保存するための、Unity の制約です）。

上の例は `Register` で部品を登録しています。`Register` を書かないスコープ型は、ライフサイクルや Factory を持つ部品を自動で登録します（同じ型が 2 つ以上ある部品を除く）。

## 個体を受け取る

`Factory<Func<ShotOrder, Shot>>` のように `Func` にすると、`Spawn` の戻り値で部品を受け取れます。戻ったときには、上の 7 まで終わっています。開始の途中で使用が終わった場合、`Spawn` は例外になります。

## 毎フレーム Spawn してよいか

よいです。繰り返し出すものは `PooledFactory` にし、`maxRetained`（待機しておく数の上限、既定 64）を、同時に使う最大の数より小さくしないでください。超えた分は返却のときに破棄され、次に作り直しになります。

## 署名の一覧

| したいこと | 型と署名 |
|---|---|
| 依存を受け取る | `IInjectable` の `void Injection(InjectableResolver resolver)` |
| 表示を写す | `IViewUpdatable` の `void UpdateView(ViewContext context)` |
| 表示の値と反映をまとめる | `IViewBindable` の `ViewBinding View { get; }` |
| 購読する | `IUsageSubscriber` の `void Subscribe(SubscriptionContext context)` |
| 後始末する | `IReleasable` の `void Release()` |
| 受け取って購読する | `ISubscriberComponent` |
| イベントを発行せずに受け取る | 注入した `IEventSource<T>` の `AsObservable()`（2.0.0 から） |
| 別の親へ移した対象を預ける | 注入した `IOwnershipTracker` の `Track(target, lifetime, visibility)`（[Lifecycle.md](Lifecycle.md)） |
| Mold を作る側になる | `ILifetimeSpawner` の `void SpawnConfigure(SpawnerBuilder builder)` と、フィールドの `[Mold("パス")]` |
| Factory を受け取る | `builder.Register().Inject(out factory)`、プールは `Inject(out pooled, maxRetained: n)` |
| スコープを定義する | `LifetimeObject` の `Install(ContainerInstaller installer)` と `Register(ComponentRegister register)`（どちらも省略できる） |
| 引数の型を決める | スコープ型に `[MoldArgument(typeof(T))]` |

`Factory` と `PooledFactory` の型引数は、引数 0〜3 個の `Action` か `Func` です。引数の型は、1 つの Factory の中で重複できません。
