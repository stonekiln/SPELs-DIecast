# 層1の P0〜P4 比較

Unity 6000.3.5f2 の専用 worktree で `Layer1Perf.LadderBuild.Build` を実行する。BuildPipeline は Windows x64 の IL2CPP Player を作成する。`--layer1-build` は出力先、`--layer1-stage` は比較対象、`--layer1-mode player-dev` は Development の指定。統合実行と結果収集は AIWorkSpace の `experiments/layer1/run/` を参照する。

| 段 | 生成・使用終了 |
|---|---|
| P0 | Instantiate と Destroy |
| P1 | Unity ObjectPool の取得と返却 |
| P2 | 個体別 VContainer LifetimeScope、注入、Dispose |
| P3 | SPELs Factory、Mold、End |
| P4 | SPELs PooledFactory、Mold、End |

ビルド時に同じ部品を1個または32個持つ Prefab を作る。P3/P4 は設定された Mold フォルダに2種類を生成し、Baker を通す。P4 の保持上限は N。実行時は取得数と部品数を照合する。生成物は計測用 worktree に残るため、PR の対象はコードと説明に限る。

PC のスモークで、P2〜P4 に全パーツが注入されること、P4 が N 個を再利用できること、Release IL2CPP で Baker と stripping を通過することを確認する。 `Layer1Run.cs` と `Editor/Layer1PlayerBuild.cs` は AIWorkSpace のゲーム用計測コードと同じ内容を使う。

## 公開パッケージとこのリポジトリを守る仕組み（2026-12-11 追加）

- `Layer1Perf.asmdef` と `Layer1Perf.Editor.asmdef` は `defineConstraints: ["LAYER1_PERF"]` を持つ。**シンボルが無いと、この中のコードはコンパイルされない**。理由: `LadderSpawner` は `[Mold]` を持つ MonoBehaviour で、Player アセンブリの全 MonoBehaviour を検査する Baker（`MoldBaker.ValidateAllTypes`）が、Mold の Prefab が無い通常のプロジェクトで Play・ビルドを止めるため。パッケージ（`Packages/`）は変更しない。
- 計測用の worktree でだけ、`Assets/Perf/csc.rsp` と `Assets/Perf/Editor/csc.rsp` に `-define:LAYER1_PERF` の1行を置く（**コミットしない**。`.git/info/exclude` に `csc.rsp` を足す）。
