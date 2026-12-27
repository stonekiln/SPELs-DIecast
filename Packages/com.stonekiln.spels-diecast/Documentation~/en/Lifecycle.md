# Usage lifetimes

[日本語](../ja/Lifecycle.md)

Building an instance and using it once are separate things. An instance made by `PooledFactory` keeps its GameObject and DI container, and is reused with new arguments and a new usage lifetime. `Factory` creates a new one every time. The order of the steps is listed in [Contract.md](Contract.md).

## Starting a use

The components that belong to one `LifetimeObject` are processed together, step by step. The component list is saved in the Editor, so membership does not change when the visual parent changes at runtime. The container is built only the first time.

Every contract is optional. Implement `IInjectable` for injection only, `IViewUpdatable` for view updates only, and `IUsageSubscriber` for subscriptions only. `ISubscriberComponent` is injection and subscription, `IViewUpdater` is injection and view update, and `ISubscribingViewUpdater` takes part in all of them. A method that is merely named `Initialize` or `Activate` is not called.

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

`LifecycleCompletion.Subscribe(Action)` calls you synchronously, once, in registration order, when that step completes successfully. You can cancel beforehand with the returned `IDisposable`. A request to end cancels the remaining callbacks, and a callback added after completion is never called. An exception thrown inside returns to the start procedure, which then skips the remaining steps and does not show the instance. Use `AsObservable()` if you need R3 operators.

Step notifications are for work that finishes synchronously on the main thread. `UpdatedView` means that each component's `UpdateView` has returned. No order is guaranteed for `SetActive` calls outside SPELs-DIecast or for notifications of other scopes.

## Subscriptions for one use

Every `IDisposable` registered on `context.Lifetime` (a `UsageLifetime`) is disposed when the use ends, and `UsageLifetime.Token` is cancelled at the same time. If one disposal fails, the rest still run and the exceptions are reported together. Anything added to a finished lifetime is disposed immediately.

Stop unregistered subscriptions and tweens in `IReleasable.Release`. Use Unity APIs and lifecycle requests on the main thread.

## LifecycleEventHub

`RootLifetimeScope` and every `LifetimeObject` register their own `LifecycleEventHub` before `Install`. A request from a child scope never reaches its parent or siblings.

```csharp
resolver.Inject(out lifecycle);

lifecycle.End.OnNext(new EndRequest());          // End the use. A pooled instance returns; others are destroyed
lifecycle.Destroy.OnNext(new DestroyRequest());  // Destroy without returning to the pool
lifecycle.Spawn.OnNext(new SpawnRequest(() => created = factory.Spawn(data)));
```

- The hub received in `Injection` is new for each use. The hub of a finished use is completed, so a late request on it does not reach the next use.
- The hub from `Container.Resolve<LifecycleEventHub>()` is for managing the instance itself. In delayed work, keep the hub or `UsageLifetime` of that use in a local variable.
- `SpawnRequest` is accepted from the start of the `Subscribed` notification until an end is requested. Calling `Spawn` on a factory directly is also fine.
- An end requested during start does not re-enter: the remaining start steps stop and the end runs. Repeated requests clean up once.

## Ending and destruction

The order is: child uses end → subscriptions of the use are disposed → `Release` (reverse order of the component list) → hide → arguments become `default`. A pooled instance then runs `Injection` once more so that argument fields become `default`, and returns. `Injected` is not notified at that time.

The instance is destroyed instead of returned after: `DestroyRequest`, creation by `Factory`, a Mold placed in a scene, a return above the retention limit, a failure during start or cleanup, or an end during injection.

`OnDestroy` runs any remaining end work while the dependency container is still alive. Calling `LifetimeScope.Dispose` or `Container.Dispose` from outside releases the container before `Release`, so this order cannot be guaranteed.

## Membership and display

DI membership does not depend on the Transform parent. Give a GameObject that you move to another parent at runtime to the injected `IOwnershipTracker`, and the original scope stays responsible for showing and destroying it. `Track` does not change the parent.

```csharp
resolver.Inject(out ownership);   // IOwnershipTracker

popup.transform.SetParent(canvas, false);
ownership.Track(popup, OwnedLifetime.Usage, OwnedVisibility.Restore);
ownership.Untrack(popup);         // Remove it without destroying it or changing its display
```

| Setting | Value | Meaning |
|---|---|---|
| When it is destroyed | `OwnedLifetime.Scope` (default) | When the scope is destroyed. It survives a return to the pool |
| | `OwnedLifetime.Usage` | When the current use ends (including a return to the pool). Only allowed during a use (`SPELS0109`) |
| When the display changes | `OwnedVisibility.Follow` (default) | Active when shown, inactive when hidden. An object tracked while shown stays shown |
| | `OwnedVisibility.Restore` | Inactive when hidden; on show, back to the state it had when tracked |
| | `OwnedVisibility.Manual` | Not touched; only destruction is handled |

Tracking the same object again with the same settings does nothing. Different settings throw (`SPELS0110`), so call `Untrack` first.

The older `LifetimeOwnership.Track(gameObject)` still behaves the same (deactivates the object at once and activates it at the next show), but is deprecated. `LifetimeOwnership` and `LifetimeObject.ChildObjects` stop being public in 2.0.0.
