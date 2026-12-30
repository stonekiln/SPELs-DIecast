# The SPELs-DIecast contract

[日本語](../ja/Contract.md)

A **Mold** is a prefab that owns one DI scope. Create instances with `Factory` or `PooledFactory`, and request End when you are done with one. See [Lifecycle.md](Lifecycle.md), [Pooling.md](Pooling.md) and [Batch.md](Batch.md) for details.

## Order of one use

All components of the scope finish each step before the next begins.

| Step | What runs | What to do there |
|---:|---|---|
| 1 | `Injection(resolver)` | Assign fields, nothing else |
| 2 | Callbacks on `resolver.Injected` | Build state from the arguments |
| 3 | `UpdateView(context)` | Copy the current state to the view |
| 4 | Callbacks on `context.UpdatedView` | Work that depends on other components' views |
| 5 | `Subscribe(context)` | Subscribe, and tie it with `.AddTo(context.Lifetime)` |
| 6 | Callbacks on `context.Subscribed` | Send the first events |
| 7 | Show | `Awake` on the first use only, `OnEnable` every time |

## Order at the end

Child uses end → subscriptions are disposed → `Release` (reverse order) → hide → return to the pool, or destroy.

## Common mistakes

- During steps 1–6 a new instance is inactive and its `Awake` has not run. Do not use values created in `Awake` from `Injection`.
- When an instance returns to the pool, `Injection` runs again to reset the arguments to `default`. `Injected` is not notified. Anything other than assignment in `Injection` also runs at that time.
- Reference-type arguments are not copied. Instances that receive the same object share it.
- Reset per-use values in `Release`, or rebuild them in `Injected`. `Awake` runs only once, so it does not reset them for the second use.
- `AddTo(this)` lasts as long as the instance; `AddTo(context.Lifetime)` lasts for one use. Use the latter in pooled Molds.
- Do not call `Container.Dispose` or `LifetimeScope.Dispose` from outside. Use End or Destroy on `LifecycleEventHub`.
- Do not keep a reference to an instance after its use ends. A pooled instance is lent to another use.

## Minimal example

This is copied from code that the tests compile and run (`Assets/Tests/Fixtures/Recipes` in the repository). Put the bullet prefab at `<prefabRoot>/Recipes/Shot.prefab`, choose `ShotLifetime` as the scope type on its `MoldMetadata`, and run **SPELs-DIecast > Rebuild open scenes**.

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

Put each class in its own file (Unity requires this to save a MonoBehaviour in a prefab).

The example registers its component in `Register`. A scope type that does not write `Register` registers the components that have a lifecycle or a Factory automatically (except components whose type appears twice or more).

## Getting the instance

With a `Func`, such as `Factory<Func<ShotOrder, Shot>>`, `Spawn` returns the component. All seven steps have finished when it returns. If the use ends while it is starting, `Spawn` throws.

## Is it safe to call Spawn every frame

Yes. Use `PooledFactory` for things you spawn repeatedly, and keep `maxRetained` (the maximum number of idle instances, 64 by default) at least as large as the number in use at once. Instances above the limit are destroyed when they return and are created again later.

## Signatures

| To | Type and signature |
|---|---|
| Receive dependencies | `void Injection(InjectableResolver resolver)` of `IInjectable` |
| Update the view | `void UpdateView(ViewContext context)` of `IViewUpdatable` |
| Describe the view's values and how to apply them | `ViewBinding View { get; }` of `IViewBindable` |
| Subscribe | `void Subscribe(SubscriptionContext context)` of `IUsageSubscriber` |
| Clean up | `void Release()` of `IReleasable` |
| Receive and subscribe | `ISubscriberComponent` |
| Receive events without being able to publish | `AsObservable()` on an injected `IEventSource<T>` (since 2.0.0) |
| Keep an object you moved to another parent | `Track(target, lifetime, visibility)` of the injected `IOwnershipTracker` ([Lifecycle.md](Lifecycle.md)) |
| Spawn Molds | `void SpawnConfigure(SpawnerBuilder builder)` of `ILifetimeSpawner`, and `[Mold("path")]` on the field |
| Get a factory | `builder.Register().Inject(out factory)`; for a pool, `Inject(out pooled, maxRetained: n)` |
| Define a scope | `Install(ContainerInstaller installer)` and `Register(ComponentRegister register)` of `LifetimeObject` |
| Declare argument types | `[MoldArgument(typeof(T))]` on the scope type |

The type argument of `Factory` and `PooledFactory` is an `Action` or `Func` with 0 to 3 arguments. One factory cannot take the same argument type twice.
