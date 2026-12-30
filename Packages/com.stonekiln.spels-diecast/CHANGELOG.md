# 変更履歴

正式版（1.0.0 以降）の変更履歴です。正式版前の変更は [0.6.1 タグの変更履歴](https://github.com/stonekiln/SPELs-DIecast/blob/0.6.1/Packages/com.stonekiln.spels-diecast/CHANGELOG.md) を参照してください。

## 2.0.0

**公開 API を整理する版です。1.5.0 で非推奨の警告が 0 なら、コードの修正は要りません。** 再生成も要りません（保存形式は 6 のままです）。1.4.x 以前からは、先に 1.5.0 へ上げて、警告を 0 にしてください。

**移行の手順**

1. 1.5.0 に上げて、非推奨の警告を 0 にする。
2. 下の「変わる挙動」に当てはまる処理がないかを確認する。
3. 2.0.0 に上げる。

**変わる挙動**

`Factory`・`PooledFactory` で作る個体は、常に Mold のルートがスコープになります。1.4.0 以降の **Use root as scope** を on にしていた Mold は、何も変わりません。off（既定）だった Mold は、次の点が変わります。シーンに置いた Mold は、これまでもこの形なので変わりません。

| 変わる点 | 確認する処理 |
|---|---|
| スコープ用の GameObject を作らず、生成元の表示親の下に個体だけを置く | 個体の `Transform` を親にたどる処理、階層を名前で探す処理 |
| 表示親の子の末尾に `[SPELs-DIecast] Spawn Holder` が 1 つ付く（個体の兄弟の番号は変わらない） | 表示親の子を数える、全部壊す処理。壊すと置き場も壊れ、次の生成で作り直す。壊した同じフレームに作った個体は一緒に片付くので、生成元の使用は End で終える |
| スコープは個体と同じ GameObject になる | スコープ型に書いた `Update`・`OnEnable` などは、個体が非 active の間（準備中、プールで待機中）は動かない |
| 診断ウィンドウの名前が、スコープ型の名前から個体の名前になる | 名前で探すテストや道具 |

`MoldMetadata` の **Use root as scope** と、メニュー **Use the root as the scope in all Molds** は無くなりました。保存済みの `rootIsScope` の値は無視します（次の版でフィールドを消します）。AI 向け出力の `rootIsScope` の欄も無くなります。

**公開をやめたもの**

| 型・メンバー | 代わり |
|---|---|
| `LifetimeOwnership`・`LifetimeObject.ChildObjects` | 注入した `IOwnershipTracker` |
| `LifetimePool`・`LifetimePoolStorage<T>`・`FactoryBinding` | 数は `PooledFactory` の `ActiveCount`・`IdleCount`。Mold 以外のプールは `UnityEngine.Pool.ObjectPool<T>` |
| `LifetimeArguments`・`LifecycleRunner`・`LifecycleParticipants` | 生成は `Factory`・`PooledFactory`。テストは `ComponentTestHost` |
| `UsageLifetime.Dispose()` の直接の呼び出し（`IDisposable` の明示的な実装になった。型は公開のまま） | 使用の終了は `LifecycleEventHub.End`。自分で作った `UsageLifetime` は `using` で終える |
| `MoldBaker` | `MoldAuthoring.RebuildOpenScenes`・`PrepareBuild`、`MoldBatch`、`MoldSettings.PrefabRoot`・`GeneratedRoot` |
| `MoldBuildGuard` | なし（ビルドのたびに自動で動く） |
| `PrefabCatalog`・`MoldEntry`・`MoldDependency` | `MoldObjects.Load`、AI 向け出力の `index.json`。テストは `MoldTestHost.WithCatalog` |
| `MoldTestHost` の `catalog` を受け取るコンストラクター | `MoldTestHost.WithCatalog` |
| `MoldMetadata.Bindings`・`EventHubMetadata` | 内部のデータ。AI 向け出力の `index.json` |
| `MoldMetadata.EditorBake` | `MoldAuthoring` |
| `MoldSceneBootstrap` | なし（事前生成がシーンに足す） |
| `SpawnerBuilder`・`ComponentRegister`・`ContainerInstaller` のコンストラクター | `SpawnConfigure`・`Register`・`Install` が受け取るものを使う |

**追加**

- `IEventSource<T>`。`EventPort<T>` を、発行できない型で受け取る。`RegisterEvent` と `RegisterEventHub` で登録したイベントは、`resolver.Inject(out IEventSource<HitEvent> hits)` のように注入でき、`hits.AsObservable()` を購読する。

**確認の範囲。** Windows 11 の PC 1 台で確認した。

- Unity 6000.3.5f2 と 6000.4.9f1 で、EditMode のテスト（462 件）と PlayMode のテスト（80 件成功、2 件は Ignore）。
- AetherAlmachina の複製で、コードを変えずに、非推奨の警告 0、**Rebuild** の生成物の差分なし、**Validate Molds**（誤り 0）、EditMode のテスト（6 件）、`Debug` シーンの IL2CPP の Player のビルドと画面なしの起動（例外なし。画面の見た目と操作は未確認）。
- Input System を入れないプロジェクトで、パッケージのコンパイル（6000.3.5f2）。
- 速度の回帰の測定（B5）は行い、下の条件を満たさなかった。遅くなる点を書いて出す。

**速度（1.5.0 との比較）。** Unity 6000.3.5f2、IL2CPP の Release Player、PC 1 台の測定。

- **プールした個体の再利用が遅くなる**（診断 off）。部品 32 個で約 10%（1 個あたり 24.4 → 26.8 µs）、部品 1 個で約 5%（3.8 → 4.0 µs）。
- ゲーム 1 本（AetherAlmachina の `Debug` シーン）の診断 off で約 5%。診断 on は、取り直しで差がなかった。
- 診断 on の測定用の 3 条件で、1〜2% 遅い。
- プールなしの生成と、1 回だけの生成の診断 off は、基準の内側。
- 原因は、表示を切り替える GameObject にスコープが同居し、`SetActive(true)` が高くなることだと見ている（Editor の試験での推定。Player では未確認）。1.4.0 と 1.5.0 で `Use root as scope` を on にしていた Mold は、もともとこの形。
- 未測定: ほかの Unity（6000.4 を含む）、Mono、モバイルと WebGL、割当、`IEventSource<T>` を使う経路、1.5.0 で `Use root as scope` を on にした形との差、1.4.0 以前との差。

## 1.5.0

再生成は要りません（保存形式は 6 のままです）。**2.0.0 で公開をやめる型とメンバーに、非推奨の予告を付ける版です。** 2.0.0 への移行は「この版で警告を 0 にする → 2.0.0 に上げる」の 2 段で済みます。使っていなければ、何もすることはありません。

**追加（予告した型の代わり）**

- `DIecast.Testing.ComponentTestHost`。Mold を作らずに、コードで組んだ部品を使い回して試す。
- `MoldTestHost.WithCatalog(catalog)`。
- `MoldAuthoring.RebuildOpenScenes()` と `MoldAuthoring.PrepareBuild(scenePaths)`。

**変わる点**

- `DIecast.Testing` は、asmdef を使わないプロジェクト（`Assembly-CSharp-Editor` のテスト）からも参照できる（`autoReferenced`）。テスト用の定義がないビルドには、これまでどおり含まれない。
- ゲーム本体（`Assembly-CSharp`・`Assembly-CSharp-firstpass`）が `DIecast.Testing` の型を使うと、コンパイルエラー `SPELS0127` になる。Player のビルドで初めて失敗するのを防ぐ。同梱の `DIecast.Compat.Generator.dll` に解析を足した。
- **`DIecast.Testing` を使うには、`Packages/manifest.json` に `"testables": ["com.stonekiln.spels-diecast"]` が要る。** 1.4.0 の説明に、この手順が抜けていました。

**非推奨**

| 予告した型・メンバー | 代わり |
|---|---|
| `LifetimeArguments`・`LifecycleRunner`・`LifecycleParticipants` | 生成は `Factory`・`PooledFactory`。テストは `ComponentTestHost` |
| `UsageLifetime.Dispose()` の直接の呼び出し | 使用の終了は `LifecycleEventHub.End`。自分で作った `UsageLifetime` は `using` で終える |
| `MoldBaker` | `MoldAuthoring.RebuildOpenScenes`・`PrepareBuild`、`MoldBatch`、`MoldSettings.PrefabRoot`・`GeneratedRoot` |
| `MoldBuildGuard` | なし（ビルドのたびに自動で動く） |
| `PrefabCatalog`・`MoldEntry`・`MoldDependency` | `MoldObjects.Load`、AI 向け出力の `index.json`。テストは `MoldTestHost.WithCatalog` |
| `MoldTestHost` の `catalog` を受け取るコンストラクター | `MoldTestHost.WithCatalog` |
| `FactoryBinding`・`MoldMetadata.Bindings`・`EventHubMetadata` | 内部のデータ。AI 向け出力の `index.json` |
| `MoldMetadata.EditorBake` | `MoldAuthoring` |
| `MoldSceneBootstrap` | なし（事前生成がシーンに足す） |
| `SpawnerBuilder`・`ComponentRegister`・`ContainerInstaller` のコンストラクター | `SpawnConfigure`・`Register`・`Install` が受け取るものを使う |

1.3.0・1.4.0 で予告した `LifetimeOwnership`・`ChildObjects`・`LifetimePool`・`LifetimePoolStorage<T>` は、そのままです。`UsageLifetime` の型は公開のままで、2.0.0 では `Dispose` が `IDisposable` の明示的な実装になります。

エラー ID を追加しました（`SPELS0125`・`SPELS0126`）。

**確認の範囲。** Windows 11 の PC 1 台で確認した。

- Unity 6000.3.5f2 と 6000.4.9f1 で、EditMode のテスト（472 件）と PlayMode のテスト（80 件成功、2 件は Ignore）。
- AetherAlmachina の複製で、テスト 2 ファイルを代わりの API に書き換え、非推奨の警告 0、EditMode のテスト（6 件）、**Validate Molds**（誤り 0）、`Debug` シーンの IL2CPP の Player のビルド。同じ複製の本体のコードから `DIecast.Testing` を使うと `SPELS0127` で止まることも確かめた（6000.3.5f2）。
- 速度の回帰の測定（B5）は省いた。1.4.0 と Player 向けのアセンブリの IL を比べ、759 のメソッドで本体の変化と削除が 0、増えたのは実行時に呼ばない 1 件で、ほかの違いは属性などの付随する情報だけだったため。

## 1.4.0

**再生成が必要です（保存形式が 5 から 6 に変わりました）。** 対象のシーンを開いて **SPELs-DIecast > Rebuild open scenes** を実行し、シーンと、変わった Prefab をコミットしてください。コードの修正は要りません（非推奨の型を使っている場合は、警告が出ます）。

**Mold を書きやすくし、Mold のルートをスコープにする指定を足した版です。**

**変わる挙動**

- `Register` を上書きしていないスコープ型（`base.Register` を呼んだ場合を含む）は、ライフサイクル・Factory・Input System の受け口を持つ部品を、その型で自動登録する。これまで解決できなかった部品が解決できるようになり、親スコープに同じ型の登録があるときは、そのスコープの部品が優先される。自動登録した部品には、VContainer の `[Inject]` も適用される。同じ型が 2 つ以上ある部品は登録しない（**Validate Molds** が `SPELS0119` で知らせる）。
- `Factory`（プールしない）で作った個体は、生成元の表示親（`Spawn` する部品の GameObject）が破棄されると、使用を終えて片付ける。これまではスコープが残っていた。

**追加**

- **ルートをスコープにする指定。** `MoldMetadata` の Inspector の **Use root as scope** を on にした Mold は、生成した個体のルートにスコープを付ける（スコープ用の GameObject を別に作らない）。既定は off で、off の Mold の形は変わらない。まとめて on にするメニュー **SPELs-DIecast > Use the root as the scope in all Molds** がある。on にした場合の違いは [Authoring.md](Documentation~/ja/Authoring.md)。
- **部品の自動登録**（上の「変わる挙動」）。
- `PooledFactory` の `ActiveCount`・`IdleCount`・`EndAll()`・`Prewarm(count)`。
- **コードから Mold を作る・直す** `DIecast.Editor.MoldAuthoring`（`Create`・`Edit`・`Plan`・`SetReference`）と、メニュー **Assets > Create > SPELs-DIecast > Mold**。
- **Lifetime のスクリプトの生成**（`MoldAuthoring.GenerateScripts`）。置き場所と名前空間の既定は Project Settings で指定する。
- **Mold catalog ウィンドウを管理画面にした。** 一覧、作成、検査、スクリプトの生成、登録のしかた（自動か手書きか）の表示と、Play 中のスコープの木・プールの表。
- `LifetimeStatistics.Describe()`・`DescribeJson()`（実行中の状態の文字列出力）。
- **テストの補助** `DIecast.Testing`（`MoldTestHost`・`SpawnedMold`・`EventRecorder<T>`）。PlayMode のテストで使う。
- AI エージェント向けの指示ファイルへの Mold の一覧の書き込み（設定の **Context file**。`<!-- spels:begin -->` と `<!-- spels:end -->` の間だけを書き換える）。
- サンプル **Shooting**。
- エラー ID を追加（`SPELS0116`〜`0124`）。

**非推奨**

- `LifetimePool` と `LifetimePoolStorage<T>`。2.0.0 で公開をやめる。数は `PooledFactory` の `ActiveCount`・`IdleCount`、Mold 以外のプールは `UnityEngine.Pool.ObjectPool<T>` を使う。

**確認の範囲。** Windows 11 の PC 1 台で確認した。

確認できたこと:

- Unity 6000.3.5f2 と 6000.4.9f1 で、EditMode のテスト（463 件）と PlayMode のテスト（80 件成功、2 件は Ignore）。
- AetherAlmachina の複製にこの版を参照させ、コンパイル、`Debug` シーンの再生成、**Validate Molds**（誤り 0）、EditMode のテスト、`Debug` シーンの Play（300 フレーム、警告とエラーなし）。
- 同じ複製の IL2CPP の Player で、`Debug` シーンがビルドでき、起動して手札まで生成されること（Unity 6000.3.5f2）。
- 同じ複製のすべての Mold で **Use root as scope** を on にした Play（エディター）。手札の兄弟の番号は変わらず、表示親の末尾に `[SPELs-DIecast] Spawn Holder` が 1 つ増える。

速度（回帰の測定 B5、1.3.0 との比較、IL2CPP の Release Player、Use root as scope は off）:

合否は「不確定あり」で、閾値を満たした記録ではない。下の実ゲームの不確定と、診断 on の未判定を記録したうえで公開する（2026-12-29 決定）。

- 診断（`EnableDiagnostics`）が off のはしご 12 条件は、すべて通過した（2 条件は取り直しで解消）。
- **診断が off の実ゲームは不確定。** 1.3.0 に対する時間の比は、本式で 1.032 倍（95% 区間 1.003〜1.066）、取り直しで 1.013 倍（0.972〜1.049）だった。1% 前後遅くなっている可能性は否定できない。
- **診断が on のときは、合否を判定できていない。** 対照（VContainer だけの条件）が 0.967 倍（取り直し 0.962 倍）で、許容の 0.97〜1.03 を外れたため。「遅くなった」と判定した条件はない。12 条件の点推定はすべて 1.00 未満（0.92〜0.99）だが、対照も同じ向きにずれたので、速くなったとは読まない。対照がずれる原因は分かっていない。

確認・測定していないこと:

- **Use root as scope** を on にしたときの速度と、IL2CPP の Player での動作。
- 1.3.0 より前の版との速度の差。
- 実ゲームは 1 本（AetherAlmachina の `Debug` シーン）だけ。保存形式 6 の生成物の影響と、実行時のコードの影響は分けていない。
- はしごは、個数 100、3 段、部品 1 と 32 の条件だけで、部品の自動登録を通らない（`Register` を書き換えた条件のため）。
- この版で足した API を使う経路の速度（項目ごとには測っていない）と、割り当て。
- 管理ウィンドウのボタンを手で操作すること（表示だけ確認した）。
- `DIecast.Testing` を PlayMode テスト用の asmdef から使うこと。
- Windows 以外、Mono の Player、ほかの PC。Unity 6000.3.5f2 以外（6000.4.9f1 を含む）の Player のビルドと速度。

## 1.3.0

**使用ごとの割当と入力の作り直しを減らし、Transform の親を移した対象の扱いを増やした版です。** 保存形式（5）は変わらず、再生成は要りません。利用者の作業はありません（非推奨の型を使っている場合は、警告が出ます）。

**追加**

- `IOwnershipTracker`。預ける期間（`OwnedLifetime`: スコープ・1 回の使用）と表示（`OwnedVisibility`: 追従・元に戻す・触らない）を選べる。`Untrack` で外せる。
- エラー ID を追加（`SPELS0109`・`0110`）。

**変更**

- `UsageLifetime.Token` と使用ごとの `LifecycleEventHub` を、使われたときに初めて作る。順番と契約は変わらない。Hub を注入する Mold で、再利用 1 回の割当が 23 個（1,328 B）から 18 個（888 B）に減った（Development ビルドでの測定）。
- 入力の Map の貸し借りで、有効な Map の集合が変わらないときは、作り直しを省く。`InputLeaseTable.Changed` の通知は従来どおり。2 件目以降の共有の貸出にかかる時間は、測定でおよそ 3 分の 1 になった。

**非推奨**

- `LifetimeOwnership` と `LifetimeObject.ChildObjects`。`IOwnershipTracker` に替える。2.0.0 で公開をやめる。`LifetimeOwnership.Track` の動作は変わらない。

**確認の範囲。** Windows 11 の PC 1 台で確認した。

確認できたこと:

- Unity 6000.3.5f2 と 6000.4.9f1 で、EditMode のテスト（378 件）と PlayMode のテスト（80 件成功、2 件は Ignore）。
- AetherAlmachina の複製にパッケージを埋め込み、コンパイル、EditMode のテスト、**Validate Molds**（誤り 0）。
- 回帰の測定（Unity 6000.3.5f2、IL2CPP の Release Player）で、診断 off の 12 条件はすべて 1.1.3 との比の 95% 区間の上端が 1.03 未満（2 条件は取り直して解消）。
- 同じ Player の実ゲームの測定で、診断 off は 1.1.3 の 0.840 倍（速い）、診断 on は 1.2.0 の 1.023 倍（95% 区間 0.989〜1.037。遅くなったとは言えない）。

判定できなかったこと:

- **診断（`EnableDiagnostics`）が on のときの速度は、合否を判定できていない。** SPELs の生成処理を通らない対照（VContainer だけの条件）が 1.2.0 の 1.053 倍（取り直し 1.059 倍）になり、許容の 0.97〜1.03 を外れたため。12 条件の比は、すべて 1 を超えた（1.02〜1.10 倍。取り直した条件は 1.03〜1.10 倍）。このうち 3 条件は 95% 区間が 1.00 を含み、取り直していない。
- **診断 on で、プールの再利用が高頻度の場合は、数% 遅くなっている可能性がある。** この 2 条件は 1.08〜1.10 倍で、対照より 3〜4% 大きい。
- 診断 on が遅く出た原因は分かっていない。ビルドごとの差と推測したが、1.2.0 に呼ばれないコードを足すだけの参考確認は 1.014 倍（2 通り）で、裏付けは得られなかった（否定もできていない）。

確認・測定していないこと:

- **比べた版。** 診断 off は 1.1.3 とだけ、診断 on は 1.2.0 とだけ比べた。診断 off の実ゲームの 0.840 倍には 1.1.4 と 1.2.0 の改善が含まれ、1.3.0 だけの効果ではない。
- **実ゲーム。** AetherAlmachina の以前の版（`d25f738`）の Debug シーンという 1 条件だけ。今の main やほかの場面では測っていない。診断 on で速くなったかは確かめられていない。起動直後ではない、定常のプレイ中の生成の頻度は測っていない。
- **条件を並べた測定。** 個数 100、VContainer だけ・プールなし・プールありの 3 通り、部品の数は 1 と 32 だけ。
- **環境。** PC 1 台、Windows、Unity 6000.3.5f2、IL2CPP の Release Player だけ。Windows 以外、Mono の Player、ほかの PC は確認していない。Unity 6000.4.9f1 では Player のビルドも速度の測定もしていない。
- **テスト。** テストは Editor の中だけで、IL2CPP の Player の上では実行していない。PlayMode の 2 件は Ignore のまま。
- **割当。** 23 個から 18 個への削減は、この版の途中の状態（`037784d`）の Development ビルドで、プールの再利用が高頻度の条件だけを測った値。公開する版では測り直していない。回帰の測定は割当を記録していない。
- **入力。** 貸出の時間（およそ 3 分の 1）と割当は、`037784d` に同じ変更を足した測定用のコードで、購読 1・8、Map 4・16 の場合だけを測った値。公開する版では測り直していない。
- **`IOwnershipTracker`。** この追加だけの速度と割当は測っていない。IL2CPP の Player と実際のゲームでの動作も確かめていない。
- **Editor の待ち時間**（再生成や Play の開始）は 1.2.0 で測った値で、この版では測っていない。
- **この版で確認の記録がない項目。** Release の Player で `LifetimeStatistics.IsAvailable` が `false` になること、誤りがあるときに `MoldBatch.Validate` が終了コード 2 を返すこと、ゲームの複製で生成先を変えて戻すこと。
- **ゲームの操作と配布物。** ゲームを実際に操作する確認と、OpenUPM から取得した公開版での確認はしていない。
- **今後の版の判断に使う測定でまだのもの。** 生成時間の内訳で Unity の `Instantiate` と SPELs の処理を分けること、`GameObject` の操作ごとの費用の分解、VContainer のソース生成器を使った場合の速度。

## 1.2.0

**開発中の検査と、生成先の設定を足した版です。** 保存形式（5）は変わらず、再生成は要りません。利用者の作業は、下の「変更」に当てはまる場合だけです。

**追加**

- `ProjectSettings/SPELs-DIecast.json` の `generatedRoot`（Project Settings の画面にも欄がある）で、生成物の置き場所を変えられる。変えると、既存のカタログを GUID を保ったまま移す。移せないものがあれば、何も変えない。
- `resolver.Inject(out a, out b)` のように、4 つまでまとめて受け取れる。
- **SPELs-DIecast > Validate Molds** と、画面なしの `DIecast.Editor.MoldBatch` の `Rebuild`・`Validate`（`-spelsReport` で JSON）・`Export`。終了コードは 0・2・3。
- 開発ビルドと Editor で、スコープとプールの数を読む `LifetimeStatistics`。`Injection`・`UpdateView`・`Subscribe`・`Show` の Profiler マーカー。
- AI 向けの出力（`ai.enabled`、既定は off）。**Export AI description** で Mold とシーンの内容を、**Export AI docs** で文書と AI エージェント向けの雛形を書き出す。
- 注入に失敗したとき、どの Mold のどの部品かを示す警告（`SPELS0111`）。例外そのものは変わらない。
- 文書を `Documentation~` に同梱（日英の契約・使用期間・プール・画面なし実行・Input System、`ai/` の雛形と `llms.txt`）。
- 重複した `IsExternalInit` で `CS0518` になるアセンブリに、定義を足すソース生成器（`Analyzers/DIecast.Compat.Generator.dll`。ソースはリポジトリの `Generator/`）。

**変更**

- `MoldBaker.GeneratedRoot` が定数からプロパティになった。属性の引数などの定数が要る場所で使っている場合は、`MoldSettings.DefaultGeneratedRoot` に替える。
- エラー ID を追加（`SPELS0099`〜`0108`、`0111`〜`0115`）。

**修正**

- `IsExternalInit` の重複についての、コメントと説明の誤り。

**確認の範囲。** Unity 6000.3.5f2 で EditMode と PlayMode のテスト、Unity 6000.4.9f1 で EditMode のテストを確認した。AetherAlmachina の複製で、事前生成・検査・テストと、生成先を移して戻す操作を確認した。AetherAlmachina の Release（IL2CPP）のビルドと起動も確認した。B5 本式通過。診断 off の対照（VContainer のみ、1.1.3 比）が 0.969 と範囲を外れたため、プール再利用と対照を 1.1.4 と追加で比べ、上端 1.03 未満を確認した。

## 1.1.4

**個体生成の費用を減らし、依存の VContainer を 1.19.0 に上げた版です。** 公開 API と保存形式（5）は 1.1.3 のままで、再生成もコードの修正も要りません。

- **呼び出しの段を減らした。** VContainer の診断（Enable Diagnostics）が on のとき、登録ごとに集めるスタックトレースの費用は、呼び出しが深いほど大きくなる。`Factory` の呼び出し（引数の入れ物の貸し戻しと Profiler マーカーの位置）と、使用開始の完了通知（`Subscribe(Action)` と `AsObservable()`）の内部を組み直し、段を減らした。購読した順に 1 回だけ呼ぶこと、途中の End や失敗で後続を呼ばないこと、例外が開始処理に戻ることは変わらない。
- **依存の VContainer を 1.18.0 から 1.19.0 に上げた。** プロジェクトの `manifest.json` に `jp.hadashikick.vcontainer` を直接書いている場合は、1.19.0 に揃える。
- **ビルドの警告を足した（`SPELS0098`）。** VContainer の診断が on のまま、Development Build でない Player をビルドすると、Console に警告を出す。設定は変えず、ビルドも止めない。
- **Play Mode のテストのたびに空の Catalog と Scene Data が残る不具合を直した。** Unity のテスト用の一時シーン（`InitTestScene<GUID>.unity`）には作らない。これまでに作られたものは自動では消さない。

**確認の範囲。** Unity 6000.3.5f2 で、EditMode と PlayMode のテスト、Input System を入れたプロジェクトでのコンパイル、Release（IL2CPP）のビルドで確認した。

**速度と割り当ての測定。** 1.1.3 との比較で、実ゲーム 1 本の Release Player では、個体生成 1 回の時間が、診断 on で約 3 割、off で約 1 割弱短くなった（値は環境とプロジェクトで変わる）。回帰ゲートは本式通過で、最初に不確定だった 3 条件は取り直しで解消した。後で速度の問題が出たときの手がかりとして 2 点を残す。
- 診断 off のプール再利用の 1 条件は、取り直しの比が 1.024（基準内だが、全条件で最大。原因は未確認）。
- 診断 off のプールなし生成は、1 フレームの割り当て量が 0.3〜0.7% 増えた（VContainer 1.19.0 によると推測）。診断 on では 1.7〜3.1% 減った。

## 1.1.3

**1.1.2 のコンパイルエラーを直す版です。** Input System（`com.unity.inputsystem`）が入っているプロジェクトでは、1.1.2 はコンパイルできません（`'SpelsMessage' is inaccessible due to its protection level`、`CS0122`）。Input System を使っていないプロジェクトには影響しません。**1.1.2 を使っている場合は、1.1.3 に上げてください。** 公開 API・保存形式（5）・実行時の挙動は変わらず、再生成は要りません。

- **原因と修正。** 1.1.2 で、例外メッセージの書式 `SpelsMessage`（`DIecast.Runtime` の `internal`）を、別アセンブリの `DIecast.Runtime.InputSystem` と `DIecast.Editor.InputSystem` からも使うようにした。しかし、この2つのアセンブリには `internal` を見せる設定（`InternalsVisibleTo`）が無かった。`Runtime/AssemblyInfo.cs` に足した。Player にも入る `DIecast.Runtime.InputSystem` の分は、Editor 限定にしていない。
- 1.1.2 の「確認の範囲」には、リリース前に PC で Unity のコンパイルとテストを行う前提と書いたが、タグ（1.1.2）の前には行えていなかった。1.1.3 以降は、**タグを打つ前に PC でのコンパイルとテストの実行を必須**にする。

**確認の範囲。** 原因の特定は、1.1.2 のコンパイルエラーの Console 表示（`InputSystemHost.cs`・`InputLeaseTable.cs` の `CS0122`・`CS1503`）と、コードの照合（`SpelsMessage` を使う別アセンブリの洗い出し）で行った。**修正後の Unity でのコンパイルとテストの実行は、タグの前に PC で行う。**

## 1.1.2

**例外のメッセージと Editor の案内を英語にした版です。** 公開 API・保存形式（5）・実行時の挙動は 1.1.1 のままで、再生成は要りません。変わるのは文字列だけです。

- **例外・Console の警告とエラーの文章を、英語だけにした。** 各メッセージの先頭に `SPELS0007` のような ID を付け、末尾に解説ページ（Reference サイトの `errors`）の URL を付けた。日本語の意味・発生条件・原因・直し方は解説ページに置く。メッセージを `Contains` で調べているテストやログの監視は、日本語の語句から ID（例: `SPELS0058`）へ直す。同じ原因の複数の箇所は同じ ID を使う。ID は一度出したら番号を変えず、欠番も再利用しない。
- **Editor の Inspector・設定画面・メニュー・ツールチップの文言も英語にした。** Inspector の案内のうち、メッセージ ID が付く原因（スコープ型の未設定・未入力の引数・事前生成の漏れ）は、HelpBox にも同じ ID を付けた。README の画面名の記述もそれに合わせた。
- **Input System のイベント生成が書く印とコメントを英語にした。** 生成物の先頭の印は英語に変わるが、1.1.1 以前の日本語の印のファイルも、生成器が書いたものとして認識し続ける（上書き保護は変わらない）。生成したファイルは、次の再生成で英語の印に置き換わる。
- 変えていないもの: コード内のコメント、Samples~ と Documentation~ の日本語、設定ファイル `ProjectSettings/SPELs-DIecast.json` の形式。

**確認の範囲。** C# の構文は解析器で確認し、Unity でのコンパイルとテストの実行は、リリース前に PC で行う前提で作った。追加したテストは ID の形式1件と、生成の印の新旧の認識3件。メッセージを日本語の語句で調べていた既存のテストは、ID で調べる形に直した。

## 1.1.1

セキュリティと堅牢性の修正版です。**公開 API・保存形式（5）・実行時の挙動は 1.1.0 のままで、再生成は要りません。** 監査（AIWorkSpace の `docs/spels-security-audit/`）で見つかった指摘のうち、利用者のコードを壊さないものだけを入れました。公開 API の整理は、評価実験の報告書に基づく次の版で、機能追加と一緒に行います。

- **Input System のイベント生成で、Map 名・Action 名をエスケープするようにした。** `.inputactions` は JSON で、名前に引用符・円記号・改行を書けるため、名前が文字列リテラルを抜けて生成コードの一部になりえた。通常の名前の生成結果は変わらない。
- **別の名前が同じ識別子になる Action を、警告して生成しないようにした。** 以前は型が重複して生成物がコンパイルできなかった。
- **自動の再生成は、生成器が書いたファイルにだけ行うようにした。** 生成物の先頭の印を確かめ、利用者が自分で書いた同名のファイルは上書きしない。衝突があれば何も書かず警告する。自動の再生成でファイルを書いたときは、Console に1行残す。`Assets` の外（`Packages` など）にある `.inputactions` からは生成しない。
- **PrefabCatalog の資産を作るとき、同じパスにある別の資産を上書きしない。** 見つけたらビルドを止めて、退避を促す。
- **`PrefabCatalog`・`MoldMetadata`・`InputMapPriority` の一覧を、読み取り専用の窓で返すようにした。** 戻り値の型（`IReadOnlyList<T>`）は同じ。以前は配列や `List` をそのまま返していたため、`(T[])` や `(List<T>)` へのキャストで中身を書き換えられた。窓は配列ごとに1回だけ作るので、呼ぶたびの割り当ては増えない。
- **Editor の File の入出力を、プロジェクトのルートからの絶対パスにした。** 現在のディレクトリを変える別の拡張があっても、意図しない場所を読み書きしない。
- `SECURITY.md` を追加した（脆弱性の報告先）。

**確認の範囲。** この版は Unity でのコンパイルとテストの実行を、リリース前に PC で行う前提で作った。追加したテストは Editor の入力生成3件、一覧の窓4件、InputMapPriority 1件。

## 1.1.0

**挙動が変わる版です（新規生成の Mold の `Awake` の時期）。** 公開 API と保存形式（5）は 1.0.4 のままなので、再生成は要りません。

- **新規生成の Mold を、最初から非 active で作るようにした。** 以前は、生成直後に Mold の全コンポーネントの `Awake`・`OnEnable` が走り、所有側がすぐ非 active にし、使用開始の最後でもう一度 active にしていた（二重の有効化）。いまは、スコープを一時的に非 active にして Mold を作り、Mold も非 active にしたうえでスコープを戻す。Mold の有効化は、使用開始の順序（注入 → UpdateView → 購読 → 表示）の最後の1回だけになる。
- **変わる挙動**
  1. 新規生成した Mold のコンポーネントの `Awake` は、生成直後ではなく表示の段階（注入・UpdateView・購読のあと）に走る。`Awake` で注入された値や購読の結果を前提にしてよくなる一方、注入より前に `Awake` が走ることを前提にしていたコードは動かなくなる。
  2. `OnEnable`・`OnDisable` の往復が、生成時に1回減る。
  3. 使用開始が表示より前に失敗した場合、そのコンポーネントの `Awake` も `OnDestroy` も呼ばれない（Unity は `Awake` を呼んでいないオブジェクトの `OnDestroy` を呼ばない）。
  4. スコープ型が自分で `OnEnable`・`OnDisable` を持つ場合は、生成時に往復が1回増える（VContainer の `LifetimeScope` と `LifetimeObject` は持たない）。
- **変わらないもの。** プールからの再利用（`PooledFactory` の2回目以降）、シーンに置いた Mold、Editor のプレビューは変えていない。
- **計測の目安。** Profiler で `SPELs-DIecast.CreateScope` と `Spawn` の時間を 1.0.4 と並べて比べる。コードを読んだだけの見積もりで、Unity での測定は未実施。

## 1.0.4

Editor だけの変更です。実行時のコード、公開 API、保存形式（5）、生成されるデータは 1.0.3 のままなので、更新しても再生成は要りません。Play に入るたびの事前生成（Rebuild open scenes）と、編集中の診断の待ち時間を減らしました。

- **1回の Bake の中で、同じ型の検査を2度しないようにした。** これまで、同じ型を全型の検査と各 Prefab・シーンの部品ごとに繰り返していた。検査に通った型を1回の Bake の間だけ覚える（失敗した型は覚えず、Bake をまたいでは持たない）。
- **複数のシーンを開いているとき、Prefab の対応表を共有するようにした。** シーンごとに全 Prefab を読み直していた。
- **Prefab を取り込むたびの設定ファイルの確認を1回にした。**（`MoldAssetPostprocessor`）
- **置いた Mold の診断の結果を覚えるようにした。** 階層を変えるたびに全 Mold へ同じ診断を繰り返していた。結果はスコープ型名と Mold の名前で決まるので、その組み合わせごとに1回だけ求める。型の定義が変わるコンパイルで消える。
- **スコープ型の選択欄（Inspector）の表示名の一覧を、描くたびに作らないようにした。**

## 1.0.3

挙動は変えていません。公開 API も保存形式（5）も 1.0.2 のままなので、更新しても再生成は要りません。新規生成の登録と、入力の配送の一時割当（GC.Alloc）・解決の手間を減らしました。

- **新規生成の登録・解決を軽くした。** `ComponentInChild` の LINQ をやめ、`MoldMetadata` の参加者の一覧を長さを決めた配列で作り、スコープ型の解決結果を型名が変わらない間は持つ（Inspector で型名を変えれば解決し直す）。Factory の対応表の検索では型名を1回だけ求める。
- **Mold のカタログ検索で、保存済みのパスの再検査をやめた。** Bake が正規化して保存した `FactoryBinding.Path` は、検査と文字列の再構築を通さずに引く。外から渡るパスを受ける公開の `PrefabCatalog.Get` は、今までどおり検査する。
- **`LifetimeOwnership.Objects`（`ChildObjects`）の読み取り専用の窓を、呼び出しごとに作らない。** 中身は追随するので、取ったあとに追加された対象も見える。
- **入力: 配送用の配列を、購読が増減するまで使い回すようにした。** 押下のたびの配列コピーがなくなる。配送の途中で外れた購読者はその通知を受けず、途中で足された購読者はその通知を受けない（次の通知から受ける）のは同じ。
- **入力: `UiPressFilter` が `PointerEventData` を使い回すようにした。** `EventSystem` が作り直されたら新しいもので作り直す。

## 1.0.2

挙動は変えていません。公開 API も保存形式（5）も 1.0.1 のままなので、更新しても再生成は要りません。使用開始・使用終了のたびに起きていた一時的なメモリ割当（GC.Alloc）を減らしました。

- **使用終了の割当を減らした。** `UsageLifetime` の終了で登録の配列コピーと例外の一覧を作らず、`LifecycleRunner` の使用開始・使用終了でクロージャとデリゲートを作らない。例外の一覧は、失敗したときだけ作る。終了の順序（登録順、Release は逆順）、終了中の再入、失敗しても残りを終了する挙動は同じ。
- **子のいない個体の終了で、子の配列と例外の一覧を作らないようにした。**
- **Factory の引数の入れ物を使い回すようにした。** `Spawn` のたびに作っていた引数の辞書と入れ物を、Factory ごとに1つにした。個体は、渡された入れ物を複製して持つので、貸出中の個体の引数がほかの `Spawn` で変わることはない。同じ Factory を開始処理の中から呼んだとき（再入）と、引数の型が重複するときは、今までどおり呼び出しごとに作る。

## 1.0.1

挙動は変えていません。公開 API も保存形式（5）も 1.0.0 のままなので、更新しても再生成は要りません。

- **Profiler で SPELs-DIecast の区間を分けて見られるようにした。** 構築が `Awake` の外（`BuildPrepared`）にあるため、生成・構築・使用開始・終了を Profiler の Hierarchy で切り分けられる。記録するのは Editor と開発ビルドだけで、リリースビルドでは何もしない。マーカーは `ProfilerCategory.Scripts`。

  | マーカー | 囲む範囲 |
  |---|---|
  | `SPELs-DIecast.Spawn` | Factory の呼び出し全体。新規生成なら生成・構築・使用開始、再利用なら使用開始 |
  | `SPELs-DIecast.CreateScope` | スコープの GameObject 作成から構築（`Build`）まで。`Spawn` の内側 |
  | `SPELs-DIecast.Build` | VContainer のコンテナ構築。`CreateScope` とシーン開始の内側 |
  | `SPELs-DIecast.BeginUse` | 使用開始（Injection から表示まで）。`Spawn` とシーン開始の内側 |
  | `SPELs-DIecast.End` | 使用終了の後始末と、プールへの返却または破棄 |
  | `SPELs-DIecast.SceneStart` | シーン開始時の Root の構築と、置いた Mold の起動 |

- **計測するときの注意:** VContainer の `EnableDiagnostics` が有効だと、登録・解決のたびにスタックトレースを取る（Player でも有効になりうる）。SPELs の処理時間を測るときは、`EnableDiagnostics` を on と off の両方で測ること。

## 1.0.0

正式版。コードは 0.6.1 から変えていません。保存形式も 5 のままなので、0.6.1 から更新するときの再生成は要りません。

- **OpenUPM から導入できるようにした。** Package Manager の My Registries で、版の一覧と更新を扱える。導入の手順は README の「インストール」を参照。Git URL の導入も、これまでどおり使える。
- **ドキュメントの主を、[リファレンスサイト](https://stonekiln.github.io/SPELs-DIecast_Reference/)にした。** 導入・概念・各機能・API と移行を載せている。パッケージの README は、導入と更新の案内に絞る（`package.json` の `documentationUrl` からも開ける）。
- 1.0.0 以降は、互換を壊す変更で major を、機能の追加で minor を、修正で patch を上げる（0.x では、互換を壊す変更で minor を上げていた）。
- 0.6.1 から引き続き、Input System 連携は実験的な機能として扱う（`com.unity.inputsystem` があるときだけコンパイルされる）。
