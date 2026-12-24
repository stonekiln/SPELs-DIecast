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

## 診断 on の費用を分ける追加の引数(2026-12-23、claude-0045)

既定(引数なし)の動作は変わらない。結果の JSON は、`--layer1-variant <名前>` を渡すとファイル名に `-<名前>` が付き、`condition.variant` に残る。

| 引数 | 内容 |
|---|---|
| `--layer1-gc disabled` | 実行中は `GarbageCollector.GCMode = Disabled`。短い走行だけに使う。診断 on の費用が走査(CPU)か GC かを分ける。マネージドヒープが `--layer1-gc-limit-mb`(既定 10240 MB)を超えたら、GC を戻して中断し、結果の `errors` に残す(PC のメモリを使い切らないため。N=3000・P=32 の P2 は約 5 GB 増える見込みで、上限に近い) |
| `--layer1-idle K` | 計測の前に、使われない VContainer の子スコープを K 個作って生かしておく。生きているスコープ数を、バッチの個数 N と独立に変える |
| `--layer1-regs M` | P2 のスコープごとに追加の登録を M 個足す。登録数を、Resolve 数(部品数 P)と独立に変える |

結果の JSON には `extra` が付く(この追加の分だけ。元の行列の集計は見ない): `gcDisabled`、`idleScopes`、`extraRegistrations`、計測バッチ 1 回のマネージドヒープの増加 `heapGrowthBytes`(GC 無効の走行では 1 バッチの割当の合計)、診断 on のときバッチ直後に生きている診断情報(`RegisterInfo`)の数 `liveDiagnosticsInfos`(idle・regs が診断のコレクターに届いたかの確認)。`idle`・`regs` は P2 のみ。

### 計時の妥当性テスト用の引数

| 引数 | 内容 |
|---|---|
| `--layer1-empty 1` | P0 のみ。何も生成しない Spawn(`default` の Lease)。計時の枠そのものの下限と刻みを測る |
| `--layer1-pad K` | Spawn の中で K µs の busy-wait を足す。測定値が足した分だけ増えるかを見る |

`extra` に `stopwatchFrequency`、`stopwatchHighResolution`、`padMicroseconds`、`emptySpawn`、`batchWallNs`(Unity の `Time.realtimeSinceStartupAsDouble` で測ったバッチ全体の実時間。各 Spawn の Stopwatch の合計との照合用)を残す。
