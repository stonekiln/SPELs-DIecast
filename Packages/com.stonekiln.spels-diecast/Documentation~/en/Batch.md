# Headless baking, checking and export

[日本語](../ja/Batch.md)

The Editor menus and `-executeMethod` run the same code. This is for CI and for tools that cannot see the screen, such as AI agents.

## Commands

```
Unity -batchmode -nographics -projectPath . -executeMethod DIecast.Editor.MoldBatch.Validate -spelsReport Logs/spels.json
```

| Method | Menu | What it does |
|---|---|---|
| `DIecast.Editor.MoldBatch.Rebuild` | SPELs-DIecast > Rebuild open scenes (open scenes only) | Bakes all Molds and all scenes included in the build |
| `DIecast.Editor.MoldBatch.Validate` | SPELs-DIecast > Validate Molds | Checks without changing anything |
| `DIecast.Editor.MoldBatch.Export` | SPELs-DIecast > Export AI description | Writes the list and contents of Molds and scenes (needs `ai.enabled`) |

## Exit codes

| Code | Meaning |
|---:|---|
| 0 | Success (no errors found) |
| 2 | The check found errors |
| 3 | The operation itself ended with an exception |

1 is not used, because Unity uses it for compile errors and the like. The methods exit by themselves, so do not add `-quit`.

## Check results

`-spelsReport <path>` writes the result as JSON. A relative path is resolved from the project root.

```json
{
  "schemaVersion": 1,
  "kind": "validation",
  "packageVersion": "1.3.0",
  "ok": false,
  "errorCount": 1,
  "infoCount": 0,
  "checked": ["Assets/DIecastMolds/Recipes/Shot.prefab"],
  "findings": [
    { "id": "SPELS0004", "severity": "error", "asset": "...", "component": "...", "message": "...", "next": "...", "url": "..." }
  ]
}
```

`next` is what to do, and `url` is the explanation page. An unassigned reference (`SPELS0113`) and a Mold without a scope type (`SPELS0004`) are information and are not counted as errors. A scope type is required only for Molds that a Factory spawns or a scene places, and those uses are reported as errors. A missing reference, whose target is gone (`SPELS0112`), is an error.

The check does not find a missing registration (a component you forgot in `Register`) statically. Run the game and look at `SPELS0025`, or `SPELS0111`, which shows where injection failed.

## AI output

Turn it on in **Project Settings > SPELs-DIecast** or in `ProjectSettings/SPELs-DIecast.json`. It is off by default, and no files are created while it is off.

```json
{ "ai.enabled": true, "ai.exportOnBake": false, "ai.outputRoot": "Assets/SPELs-DIecast/Generated/ai" }
```

- `index.json` is the list; `molds/*.json` and `scenes/*.json` hold the contents. String values are reported by length only, and no timestamps are written. `sourceHash` tells whether the source asset has changed.
- With `ai.exportOnBake` on, every bake also writes the output.
- **SPELs-DIecast > Export AI docs** copies these documents and the template for AI agents to `<ai.outputRoot>/docs`, because the package itself lives under `Library`, in a folder whose name changes with the version.

## Changing the generated folder

`generatedRoot` (default `Assets/SPELs-DIecast/Generated`) sets where the generated catalogs live. Changing it in **Project Settings > SPELs-DIecast** moves the existing catalogs while keeping their GUIDs. If anything cannot be moved, nothing changes and the reason is shown.
