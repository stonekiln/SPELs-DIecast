# Pooling

[日本語](../ja/Pooling.md)

SPELs-DIecast uses `UnityEngine.Pool.ObjectPool<T>`. The type of the field (`Factory<TDelegate>` or `PooledFactory<TDelegate>`) decides whether instances are pooled. Any Mold can be pooled.

## Registering and spawning

```csharp
[Mold("Recipes/Shot")] PooledFactory<Func<ShotOrder, Shot>> shots;

// Inside ILifetimeSpawner.SpawnConfigure
builder.Register().Inject(out shots, maxRetained: 32);

// When you need one
Shot shot = shots.Spawn(order);
```

- The pool is held by a `LifetimePool` that is added to the spawner's GameObject automatically and managed by the parent scope. You do not place it in a scene. `ActiveCount` (lent out) and `IdleCount` (waiting) of the `PooledFactory` show the number of instances.
- Each `Inject` binding has its own pool. Instances and parent containers are never mixed between bindings.
- An idle instance is reused if there is one; otherwise an instance and its DI container are created from the prefab.
- `maxRetained` limits the number of idle instances, not the number lent out at once. Returns above the limit are destroyed.
- The returned instance has finished all start steps and is shown. If it ends during start, `Spawn` throws.
- Spawning fails after the owner's use has ended.

## Reuse and arguments

Each use sets the arguments, creates a new `UsageLifetime`, and then runs the order in [Contract.md](Contract.md). The `LifecycleEventHub` is also separate for each use, but is created when it is first injected in that use (`UsageLifetime.Token` is likewise created when first read). Fixed services and MonoBehaviour singletons are not rebuilt.

- Receive variable arguments in `Injection` every time. A fixed singleton that takes one in its constructor keeps the old reference.
- The contents of an argument object are not reset automatically. `null` and the `default` of a value type are valid arguments.

## Returning

`EndRequest` means "end this use". The type used to create the instance decides whether it returns or is destroyed, so the instance does not need to know which. `DestroyRequest` always destroys.

The internal state of fixed services, game state and unregistered subscriptions are not reset automatically. Reset them in `IReleasable` or in a callback on `Injected`. Do not use a reference after the return; the same instance is lent to another use.

## Ending all and creating ahead

- `shots.EndAll()` ends the use of every instance lent out at the time of the call (they return to the pool). Instances spawned while ending are not included.
- `shots.Prewarm(count)` creates idle instances until the lent and idle instances together number `count`. It only builds the container; `Injection`, `Subscribe`, showing and `Awake` happen at the first use. There are no arguments yet, so `[Inject]` members receive default values at that time. Call it after the owner has started, with a `count` no larger than `maxRetained` (otherwise `SPELS0118`).

## Children of a pooled parent

When a parent returns, all its children (lent and idle) end before the parent's subscriptions are disposed and before its `Release`. Grandchildren end before children.

| Child declared with | When the parent returns | When the parent is lent again |
|---|---|---|
| `PooledFactory` | Returns to the child pool; not destroyed | An idle instance is reused with new arguments when the parent calls `Spawn` |
| `Factory` | Destroyed | A new one is created when the parent calls `Spawn` |

- Children are not restarted automatically. The parent calls `Spawn` for the children it needs in every use.
- A child pool belongs to the parent instance. It survives the parent's return, and is destroyed with the parent.
- If a child's `Release` fails, the parent is destroyed instead of returned.
- If the parent returns while a child is starting, that child is destroyed and `Spawn` throws.

## Delayed work and destruction

The `LifecycleEventHub` received in `Injection` differs for each use, so a late request does not reach the next use. In a delayed callback, keep the current `UsageLifetime` and hub in local variables. Reading a field later gives the value of the new use.

An idle instance destroyed from outside is created again on the next spawn. Destroying the parent ends both lent and idle instances, and destroys child containers before the parent's.

## Checking the retention limit

In the Editor and Development Builds, `DIecast.Lifetimes.LifetimeStatistics.Capture(scopes, pools)` reports, for each pool, the active and idle counts, reuses (`Hits`), creations (`Misses`) and returns destroyed above the limit (`Discarded`). If `Discarded` keeps growing, `maxRetained` is too small. Release builds do not count (`LifetimeStatistics.IsAvailable` is `false`).

## Driving instances from outside

SPELs-DIecast does not call your components every frame. To advance bullets with a method such as `Step(float deltaTime)`, keep a list on the side that receives the value returned by `Spawn` and call it in order.

- If an instance requests End inside `Step`, the return completes within that call. Do not remove items while iterating the list forwards (iterate backwards, or remove the finished ones afterwards).
- A returned instance becomes a different use on the next `Spawn`. Remove it from your list (the component can report it from its `Release`). Anything registered on `context.Lifetime` is released when the use ends.
- Timing guidance will be added as a table with its conditions in a release where the performance regression gate has been measured.
