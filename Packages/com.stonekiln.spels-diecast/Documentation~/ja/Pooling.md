# プーリング

[English](../en/Pooling.md)

`UnityEngine.Pool.ObjectPool<T>` を使います。プールするかどうかは、フィールドの型（`Factory<TDelegate>` か `PooledFactory<TDelegate>`）で決まります。どの Mold もプールできます。

## 登録と取得

```csharp
[Mold("Recipes/Shot")] PooledFactory<Func<ShotOrder, Shot>> shots;

// ILifetimeSpawner.SpawnConfigure の中
builder.Register().Inject(out shots, maxRetained: 32);

// 使うとき
Shot shot = shots.Spawn(order);
```

- プールは、スポナーの GameObject に自動で付く `LifetimePool` が持ち、親スコープが管理します。シーンに手で置く必要はありません。個体の数は `PooledFactory` の `ActiveCount`（貸出中）と `IdleCount`（待機中）で確認できます。
- プールは、`Inject` した束縛ごとに別です。別の束縛どうしで、個体や親のコンテナは混ざりません。
- 待機中の個体があれば再使用し、なければ Prefab から個体と DI コンテナを作ります。
- `maxRetained` は待機しておく数の上限で、同時に貸し出せる数の上限ではありません。超えた返却は破棄します。
- 返ってくる個体は、開始がすべて終わり、表示された状態です。開始の途中で終了した場合は例外になります。
- 所有元の使用が終わった後の取得は失敗します。

## 再使用と引数

各使用では、引数を設定し、新しい `UsageLifetime` を作ってから、[Contract.md](Contract.md) の順番を実行します。`LifecycleEventHub` も使用ごとに別のものですが、その使用で初めて注入されたときに作ります（`UsageLifetime.Token` も、初めて読まれたときに作ります）。固定のサービスや MonoBehaviour の Singleton は作り直しません。

- 可変の引数は、毎回 `Injection` で受け取ってください。固定の Singleton のコンストラクターに渡して保持すると、中の参照は更新されません。
- 引数のオブジェクトの中身は、自動では戻りません。`null` や値型の `default` も引数にできます。

## 返却

`EndRequest` は「使用を終える」要求です。返却か破棄かは、生成した側の型で決まります。個体は、どちらで作られたかを知る必要がありません。`DestroyRequest` は、必ず破棄します。

固定のサービスの内部の状態、ゲームの状態、登録していない購読は、自動では戻りません。`IReleasable` か `Injected` の処理で戻してください。返却後の参照は使わないでください。同じ個体が、別の使用に貸し出されます。

## まとめて終える・先に作る

- `shots.EndAll()` は、呼んだ時点で貸し出し中の個体の使用をまとめて終えます（個体はプールへ戻ります）。終える途中で新しく貸し出した個体は対象にしません。
- `shots.Prewarm(count)` は、貸し出し中と待機の合計が `count` になるまで、待機個体を先に作ります。作るのはコンテナの構築までで、`Injection`・`Subscribe`・表示と `Awake` は最初に使うときです。引数はまだ無いので、構築時の `[Inject]` には既定値が渡ります。親の使用開始の後に呼び、`count` は `maxRetained` 以下にします（超えると `SPELS0118`）。

## 親がプール対象のときの子

親が返却されるとき、すべての子（貸出中も待機中も）が、親の購読解除と `Release` より先に終了します。子の孫は、子より先に終了します。

| 子の宣言 | 親の返却で | 親の再貸出で |
|---|---|---|
| `PooledFactory` | 子のプールへ戻る。破棄しない | 親のコードが `Spawn` を呼ぶと、待機中の個体が新しい引数で再利用される |
| `Factory` | 破棄される | 親のコードが `Spawn` を呼ぶと、新しく作られる |

- 子を自動で出し直す仕組みはありません。親は使用のたびに、必要な子を `Spawn` してください。
- 子のプールは、親の個体に属します。親が返却されても残り、親が破棄されると中の子も破棄されます。
- 子の `Release` が失敗した場合、親は返却されずに破棄されます。
- 子の開始中に親が返却されると、その子は破棄され、`Spawn` は例外になります。

## 古い処理と破棄

`Injection` で受け取る `LifecycleEventHub` は使用ごとに違うので、遅れて送った要求は次の使用に届きません。遅延するコールバックでは、その時点の `UsageLifetime` と Hub をローカル変数に保持してください。後でフィールドを読むと、新しい使用の値になります。

外から破棄された待機中の個体は、次の取得で作り直します。親の破棄では、貸出中と待機中の両方を終了し、子のコンテナを親より先に破棄します。

## 保持数の確認

Editor と Development Build では、`DIecast.Lifetimes.LifetimeStatistics.Capture(scopes, pools)` で、プールごとの使用中・待機中・再利用（`Hits`）・新規作成（`Misses`）・上限超えの破棄（`Discarded`）を読めます。`Discarded` が増え続けるなら、`maxRetained` が足りません。Release ビルドでは数えません（`LifetimeStatistics.IsAvailable` が `false`）。

## 外から進める

SPELs-DIecast は、部品を毎フレーム呼ぶ仕組みを持ちません。弾を `Step(float deltaTime)` のようなメソッドで進めるときは、`Spawn` の戻り値を受け取った側が一覧を持ち、順に呼んでください。

- `Step` の中で個体が End を要求すると、呼び出しの中で返却まで終わります。一覧を前から回しながら要素を消さないでください（後ろから回すか、終わったものを後でまとめて外します）。
- 返却された個体は、次の `Spawn` で別の使用になります。一覧から外してください（部品の `Release` で知らせる方法があります）。`context.Lifetime` に登録した処理は、使用の終了で解除されます。
- 時間の目安は、性能の回帰ゲートの測定がそろった版で、条件つきの表として載せます。
