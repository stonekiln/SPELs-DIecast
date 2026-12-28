## SPELs-DIecast

- Read `<docs>/en/Contract.md` before you change a Mold or a scope (Japanese: `<docs>/ja/Contract.md`).
- Molds live under `<prefabRoot>`. Do not edit files under `<generatedRoot>`; they are generated.
- To find a Mold, read `<aiOutputRoot>/index.json`. Open `molds/<name>.json` for its hierarchy and references instead of reading prefab YAML.
- After you change a prefab, a scope type or a `Factory` field, run:
  `Unity -batchmode -nographics -projectPath . -executeMethod DIecast.Editor.MoldBatch.Validate -spelsReport Logs/spels.json`
  Exit code 0 means no errors, 2 means findings, 3 means the check itself failed. Do not add `-quit`.
- Each finding has an `id`, a `next` line and a `url`. Follow `next`, then run the command again.
- Create or change Molds with `DIecast.Editor.MoldAuthoring` (see `<docs>/en/Authoring.md`), not by editing prefab YAML.
- A scope type that does not override `Register` registers its components automatically. The check does not find a component that is missing from a hand-written `Register`. That appears when the game runs, as `SPELS0025` or `SPELS0111`.
- `Injection` only assigns fields. Subscribe in `Subscribe`, and add `.AddTo(context.Lifetime)`.
