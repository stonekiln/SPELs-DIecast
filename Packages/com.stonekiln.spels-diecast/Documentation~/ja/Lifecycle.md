# 使用期間

[English](../en/Lifecycle.md)

個体の構築と、1 回の使用は別のものです。`PooledFactory` で作った個体は GameObject と DI コンテナを保持し、引数と使用期間を差し替えて再使用します。`Factory` は毎回作ります。順番の一覧は [Contract.md](Contract.md) にあります。

## 使用開始

同じ `LifetimeObject` に属する部品を、段階ごとにまとめて処理します。部品の一覧は Editor で保存するので、実行時に表示上の親が変わっても所属は変わりません。コンテナの構築は、個体の初回だけです。

各契約は任意です。注入だけなら `IInjectable`、表示の更新だけなら `IViewUpdatable`、購読だけなら `IUsageSubscriber` を実装します。注入と購読は `ISubscriberComponent`、注入と表示の更新は `IViewUpdater`、すべてに参加するなら `ISubscribingViewUpdater` です。`Initialize` や `Activate` のような名前のメソッドを定義しても、呼ばれません。

```csharp
public void Injection(InjectableResolver resolver)
{
    resolver.Inject(out skill);
    resolver.Injected.Subscribe(Initialize);
}

public void UpdateView(ViewContext context)
{
    Draw(skill);
    context.UpdatedView.Subscribe(AlignToOtherViews);
}

public void Subscribe(SubscriptionContext context)
{
    damageEvent.Subscribe(OnDamage).AddTo(context.Lifetime);
    context.Subscribed.Subscribe(Begin);
}
```

`LifecycleCompletion.Subscribe(Action)` は、その段階が正常に完了すると、登録順に一度だけ同期で呼びます。返された `IDisposable` で、事前に解除できます。終了の要求が届くと残りの登録は取り消され、完了した後に登録しても呼ばれません。中で起きた例外は開始の処理へ戻り、後の処理と表示は行いません。R3 の演算子を使うときは `AsObservable()` を使います。

段階の通知は、メインスレッドで同期的に終わる処理が対象です。`UpdatedView` は、各部品の `UpdateView` が戻った時点を表します。管理外の `SetActive` や、ほかのスコープとの通知の順番は保証しません。

## 使用期間の購読

`context.Lifetime`（`UsageLifetime`）に登録した `IDisposable` は、使用の終了でまとめて解除されます。`UsageLifetime.Token` も、同じ時点でキャンセルされます。1 件の解除が失敗しても残りを続け、例外はまとめて報告します。終了した期間へ追加したものは、その場で解除されます。

登録していない購読や Tween は、`IReleasable.Release` で止めてください。Unity の API と使用期間の要求は、メインスレッドで扱います。

## LifecycleEventHub

`RootLifetimeScope` と各 `LifetimeObject` は、`Install` より前に自分専用の `LifecycleEventHub` を登録します。子スコープの要求が、親や兄弟に混ざることはありません。

```csharp
resolver.Inject(out lifecycle);

lifecycle.End.OnNext(new EndRequest());          // 使用を終える。プールの個体は返却し、それ以外は破棄する
lifecycle.Destroy.OnNext(new DestroyRequest());  // プールへ返さず、破棄する
lifecycle.Spawn.OnNext(new SpawnRequest(() => created = factory.Spawn(data)));
```

- `Injection` で受け取る Hub は、使用ごとに新しくなります。終了した使用の Hub は完了状態になり、古い Hub への要求は次の使用に届きません。
- `Container.Resolve<LifecycleEventHub>()` で直接得る Hub は、個体そのものを操作する管理用です。遅延する処理では、その使用で受け取った Hub か `UsageLifetime` をローカル変数に保持してください。
- `SpawnRequest` は、`Subscribed` の通知が始まってから、終了が要求されるまで受け付けます。`Factory` の `Spawn` を直接呼んでもかまいません。
- 終了の要求が開始の途中に届いても再入はせず、残りの開始を止めて終了へ進みます。要求が重なっても、後始末は 1 回です。

## 終了と破棄

子スコープの使用終了 → 使用期間の購読解除 → `Release`（部品の一覧の逆順）→ 非表示 → 引数の `default` 化、の順で処理します。プールの個体は、`Injection` をもう一度実行して引数のフィールドを `default` にしてから返却します。このとき `Injected` は通知しません。

次の場合は、返却せずに破棄します: `DestroyRequest`、`Factory` で作った個体、シーンに置いた Mold、保持の上限を超えた返却、開始や後始末の失敗、注入の途中で終了した場合。

`OnDestroy` では、残っている終了の処理を、依存先のコンテナが生きているうちに行います。`LifetimeScope.Dispose` や `Container.Dispose` を外から直接呼ぶと、`Release` より先にコンテナが解放されるので、この順番は保証できません。

## 所属と表示

DI の所属は、Transform の親とは独立しています。実行中に別の親へ移す GameObject は、注入した `IOwnershipTracker` に預けると、元のスコープが表示と破棄を担当します。`Track` は親を変えません。

```csharp
resolver.Inject(out ownership);   // IOwnershipTracker

popup.transform.SetParent(canvas, false);
ownership.Track(popup, OwnedLifetime.Usage, OwnedVisibility.Restore);
ownership.Untrack(popup);         // 破棄も表示の変更もせずに外す
```

| 指定 | 値 | 意味 |
|---|---|---|
| いつ破棄するか | `OwnedLifetime.Scope`（既定） | スコープが破棄されるとき。プールへ返っても残る |
| | `OwnedLifetime.Usage` | 今の使用が終わるとき（プールへの返却を含む）。使用の最中にだけ指定できる（`SPELS0109`） |
| 表示が変わったとき | `OwnedVisibility.Follow`（既定） | 表示で active、非表示で inactive。表示中に預けたら表示のまま |
| | `OwnedVisibility.Restore` | 非表示で inactive、表示では預けたときの状態へ戻す |
| | `OwnedVisibility.Manual` | 触らず、破棄だけを任せる |

同じ対象を同じ指定で預け直しても何も起きません。違う指定なら例外（`SPELS0110`）になるので、先に `Untrack` してください。

以前の `LifetimeOwnership.Track(gameObject)` は、同じ動作（その場で非 active にし、次の表示で active にする）のまま使えますが、非推奨です。`LifetimeOwnership` と `LifetimeObject.ChildObjects` は、2.0.0 で公開をやめます。
