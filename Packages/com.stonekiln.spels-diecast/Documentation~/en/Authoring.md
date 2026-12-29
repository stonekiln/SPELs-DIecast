# Creating and testing Molds

[日本語](../ja/Authoring.md)

The APIs and windows for writing Molds, added in 1.4.0. For how Molds behave at run time, see [Contract.md](Contract.md).

## Creating and changing Molds from code

`DIecast.Editor.MoldAuthoring` works in Edit Mode only. It adds components, sets references and bakes in a single save, and saves nothing if any step fails. Use it instead of writing prefab YAML.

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

| Operation | What it does |
|---|---|
| `Create(moldPath, scopeType, build)` | Creates a new Mold and returns its asset path. `SPELS0120` if a prefab is already there. With a `null` `scopeType` the scope type is left unset |
| `Edit(moldPath, edit)` | Changes an existing Mold. `SPELS0121` if there is none |
| `Plan(moldPath, scopeType, build)` | Saves nothing and returns the changes and the reasons it would stop (`MoldPlan`). `build` is really called, so do not change the project or open scenes in it |
| `SetReference(component, field, target)` | Sets a serialized reference. `SPELS0122` if the field does not exist or cannot hold the object (Unity would silently set `null`) |

`moldPath` is relative to the Mold folder, without an extension. **Assets > Create > SPELs-DIecast > Mold** in the Project window creates an empty Mold. Keep each component class in its own file under Assets; other components cannot be saved in a prefab (`SPELS0123`).

## Generating a Lifetime script

`MoldAuthoring.GenerateScripts(moldPath, options)` writes the Lifetime class of a Mold **once**, then sets it as the scope type and bakes after compilation. The generated files are your code; SPELs-DIecast never rewrites them. If a file or type with the same name exists, nothing is written (`SPELS0124`).

| `MoldScriptOptions` | When not given |
|---|---|
| `ClassName` | Prefab name + `Lifetime` |
| `Folder` | The value in **Project Settings > SPELs-DIecast** (default `Assets/DIecastScripts`). `{name}` is the prefab name |
| `Namespace` | The value in the settings. No namespace if empty |
| `ArgumentTypes` | No arguments. Given types get `[MoldArgument]` |
| `WithEvents` | `false`. `true` also writes event and Installer files |
| `ExistingScopeType` | Sets this type without writing any file |

In the Editor with a window, the type is set automatically after compilation. In `-batchmode`, it is set by **Rebuild** on the next launch or by `MoldAuthoring.ApplyPendingScripts()`. **Generate script...** in the Inspector and the Mold catalog window call the same thing.

## Mold catalog window

Open it with **SPELs-DIecast > Mold catalog**.

- **Molds**: every Mold and its state (no scope type, waiting for compilation, type not found and so on). Create, check, rebuild and generate scripts. Molds with a matching type found can be set together. An expanded row shows whether registration is automatic or hand-written, and which types are not registered because there are two or more (the Inspector shows it too).
- **Runtime**: the scope tree during Play, and the lent and idle counts of each pool.

`DIecast.Lifetimes.LifetimeStatistics.Describe()` (text) and `DescribeJson()` (JSON) give the same information. It is counted only in the Editor and Development Builds.

## Using the root as the scope

With **Use root as scope** on in the `MoldMetadata` Inspector, an instance spawned by a `Factory` gets its scope on its root GameObject. With it off (the default), a separate scope GameObject is created and the instance is placed under it. Molds placed in a scene always use the root, whatever the setting.

| | Off (default) | On |
|---|---|---|
| Hierarchy | A scope under the owner Lifetime, the instance under it | Only the instance, under the spawner's display parent |
| Name in the diagnostics window | Scope type name | Instance name |
| Children of the display parent | No extra object | One `[SPELs-DIecast] Spawn Holder` kept last (sibling indices of instances do not change) |

When you turn it on, check code that walks up from an instance's Transform or searches the hierarchy by name. Destroying all children of the display parent also destroys the holder, which is recreated at the next spawn. An instance spawned in that same frame is cleaned up with it, so end the uses with End instead. **SPELs-DIecast > Use the root as the scope in all Molds** turns it on for every Mold.

## Spawning in tests

The `DIecast.Testing` assembly is a small tool to spawn and end Molds from PlayMode tests. It is not included in other builds.

First list the package in `Packages/manifest.json`; without this the assembly is not compiled.

```json
"testables": ["com.stonekiln.spels-diecast"]
```

In a test asmdef, add `DIecast.Testing` to the references. Projects without asmdefs (tests in an `Editor` folder) can use it as is (since 1.5.0). Using it from game code (code in neither an `Editor` folder nor an asmdef) is a compile error, `SPELS0127`, because the test helpers are not included in Player builds.

```csharp
using var host = new MoldTestHost(builder => builder.RegisterEvent<HitEvent>());
using var hits = new EventRecorder<HitEvent>(host.Resolve<EventPort<HitEvent>>());

SpawnedMold target = host.Spawn(targetPrefab, new TargetOrder(3));
target.Resolve<Target>().Damage(3);

Assert.AreEqual(1, hits.Events.Count);
target.End();
```

Register in `register` the services the Mold receives from its parent. If the Mold spawns other Molds, create the host with `MoldTestHost.WithCatalog(catalog, register)` and pass the scene's generated catalog (`Catalog_*.asset`) as a `ScriptableObject`. `Dispose` destroys the host and everything it spawned.

## Testing components without a Mold

`ComponentTestHost` reuses the components of a GameObject built in code as one instance (since 1.5.0). Pass the arguments to `Begin`, and end the use with `End` (or an EndRequest from a component). Components are called in the same order as when a `PooledFactory` instance is returned and rented again.

```csharp
using var host = new ComponentTestHost(cardObject, builder => builder.RegisterEventHub<CardEventHub>());
host.Begin(firstSkill);
host.End();
host.Begin(secondSkill);
Assert.AreEqual(LifecycleState.Active, host.State);
```

Components with SPELs interfaces are registered automatically; register the others in `register`. Components with Factories are not supported, so use `MoldTestHost` for them.

## Baking from code

`MoldAuthoring.RebuildOpenScenes()` is the same as the **Rebuild open scenes** menu. Before passing a scene that is not in Build Settings to `BuildPipeline.BuildPlayer`, call `MoldAuthoring.PrepareBuild(scenePaths)`.

## Instruction files for AI agents

Turn on AI support in **Project Settings > SPELs-DIecast** and set **Context file** (for example `AGENTS.md`). The list of Molds (name, scope type, arguments) is written between these two lines. A file without the markers is never changed.

```
<!-- spels:begin -->
<!-- spels:end -->
```

It is updated at every bake, by **SPELs-DIecast > Update AI context file** and by `MoldBatch.Export`.
