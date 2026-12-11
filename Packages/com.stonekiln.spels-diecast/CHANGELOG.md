# 変更履歴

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

## 0.6.1

- **シーンに置いた Mold が、シリアライズできない型の引数を持つとき、置いた時点で Console にエラーを出すようにした。** これまでは Play に入るとき・ビルドのときまで気づけなかった（その検査は残る）。階層の変更・シーンを開いたとき・コンパイル後に確認し、同じ内容は繰り返さず、直ったあとに再発すればもう一度出す。エラーをクリックすると該当の Mold が選ばれる。
  - Mold の Inspector（`MoldMetadata`）にも理由を出す。置いたインスタンスはエラー、Prefab の資産は「Factory 専用」の案内（Factory で生成するだけなら、実行時の型を引数にしてよい）。
  - 引数が未入力、スコープ型が未設定などは、置いた直後は入力の途中なので Console には出さない（Inspector の警告と、Play・ビルドの検査は従来どおり）。

## 0.6.0

- **破壊的変更: Mold（Mold を置くフォルダ配下の Prefab）の中に、別の Mold を Prefab の入れ子で入れると、事前生成が `BuildFailedException` で止まるようにした。** Mold は単一のスコープで、これまでは子の Mold の部品が親の部品として平坦化され、子のスコープが作られないまま静かに誤動作していた。メッセージに、入れ子の位置と入れ子にした Mold のパスを示す。
  - 判定は、入れ子インスタンスの元アセットが Mold を置くフォルダ配下かで行う（事前生成の順序に左右されない）。普通の Prefab（フォルダの外）を経由して入っている Mold も対象。
  - 対象外: Mold を置くフォルダの外にある普通の Prefab の入れ子、Mold のルート自身が Variant であること。
  - 移行: 入れ子にしていた Prefab を Mold を置くフォルダの外へ（`.meta` ごと）移すか、独立した Mold としてシーンに置く。

## 0.5.0

破壊的変更を含みます。書き換えの一覧は下の表のとおりです。

- **破壊的変更:** Factory の型を、デリゲートを包む2型にそろえた。`Factory<TDelegate>`（生成のたびに個体を作る。使用終了で破棄）と `PooledFactory<TDelegate>`（プールした個体を再利用する。使用終了でプールへ戻る）で、`TDelegate` は `Action` 系列か `Func` 系列（引数0〜3個）。呼び出しはどちらも `factory.Spawn(引数)` のまま（`Spawn` はデリゲート型のプロパティ）。
- **破壊的変更:** `RegisterPooled` を廃止し、`Register()` だけにした。プールの有無はフィールドの型で決まり、プール固有の設定は `PooledFactory` の `Inject` の引数（`maxRetained`、既定 64）で渡す。`Register(GameObject prefab)`（移行用）も同じ。素のデリゲートで受け取る `Inject(out Func<…>)` / `Inject(out Action<…>)` は、プールしない。
- **破壊的変更:** `ReleaseRequest` を `EndRequest` に、`LifecycleEventHub.Release` を `LifecycleEventHub.End` に改名した。使用を終える要求で、返却か破棄かは生成側の宣言で決まる（`PooledFactory` はプールへ返却、`Factory` と置いた Mold は破棄）。個体は自分の生成方法を知らなくてよい。`DestroyRequest` は、プールせず必ず破棄する要求のまま。`IReleasable.Release`（後始末）とは別のもの。
- Baker は、Factory の型引数が `Action` / `Func`（引数0〜3個）でないとき、独自のデリゲート型のときにエラーにする。`[MoldArgument]` との照合は、デリゲートの引数（`Func` の戻り値の型を除く）で行う。
- **再ベイクが必要:** 保存済みの Mold メタデータは `FactoryType` を型名の文字列で持つため、0.5.0 に上げたら事前生成をやり直す（メニューの Rebuild open scenes。Play 直前とビルド直前にも自動で走る）。
- 親がプール対象のときの子の扱いを、契約にした（テストを追加）。親の返却で全ての子が先に終了し、`PooledFactory` の子は自分のプールへ戻り、`Factory` の子は破棄される。親は使用のたびに `Spawn` を呼び直す（再開は手動）。子を残して自動で再開する機能は無い。

| 旧 | 新 |
|---|---|
| `ActionFactory` / `ActionFactory<T1>` / `<T1,T2>` / `<T1,T2,T3>` | `Factory<Action>` / `Factory<Action<T1>>` / `Factory<Action<T1,T2>>` / `Factory<Action<T1,T2,T3>>` |
| `Factory<TResult>` / `<T1,TResult>` / `<T1,T2,TResult>` / `<T1,T2,T3,TResult>` | `Factory<Func<TResult>>` / `Factory<Func<T1,TResult>>` / `Factory<Func<T1,T2,TResult>>` / `Factory<Func<T1,T2,T3,TResult>>` |
| `RegisterPooled(n)` で受け取る `Factory<…>` | `PooledFactory<…>`、`Register().Inject(out factory, maxRetained: n)` |
| `RegisterPooled()` | `Register()` と `PooledFactory<…>` |
| `ReleaseRequest` / `hub.Release` | `EndRequest` / `hub.End` |

## 0.4.0

- **Input System 連携を追加した（実験的）。** `com.unity.inputsystem` があるときだけコンパイルされる（`DIECAST_INPUT_SYSTEM`）。詳細は `Documentation~/InputSystem.md`。
  - 核（`Runtime/InputSystem`）: Map の貸出（参照カウント、排他、資産の複製）、Action → `EventPort` の橋渡し、Map の優先順位（`InputMapPriority`、並び順）、押下フィルター（`IInputPressFilter`）、Enable 直後の初期通知の除去、スコープ部品（`InputSystemHost`・`InputSystemLifetime`・`InputMapRequester`）。
  - UI ゲート（`Runtime/InputSystem.UI`、uGUI が必要）: UI の上で始まったクリックを Map の Action へ通さない。
  - Editor（`Editor/InputSystem`）: 優先順位の Inspector、Map 名のプルダウン、同じキーを bind した Map の表示と生成時の警告、`.inputactions` からのイベント生成（Assets > SPELs-DIecast > Generate Input Events）。
  - コア・保存形式の変更はない。Unity での確認は仮想デバイスの範囲。
- InputSystem サンプルを追加した。上の機能を使う最小の例。
- **修正: Player ビルドで、シーンに置いた Mold が起動しなかった。** ビルド中のシーンは Prefab の情報が外れているため、置いた Mold を通常の部品として扱っていた。ビルド時は保存したシーンを調べて置いた Mold を特定する。あわせて、EditorOnly のオブジェクトはビルド用カタログに含めない。

## 0.3.2

- 引数を入力できるのを、シーンに置いた Mold だけにした。Prefab の資産側の Inspector は引数の型の一覧だけを示し、値は入力できない。事前生成のたびに、資産側のスロットの「入力済み」の印を外すので、置いた Mold が Prefab の値を引き継いで入力済みに見えることはない。Factory で生成するときは、これまでどおり `Spawn` の引数だけが使われる。既に Prefab 側へ入力していた既定値は、次の事前生成で外れる。

## 0.3.1

- **破壊的変更:** Mold を置く既定のフォルダを `Assets/SPELs-DIecast/Prefabs` から `Assets/DIecastMolds` に変えた。`ProjectSettings/SPELs-DIecast.json` で場所を決めているプロジェクトは影響を受けない。設定が無く、旧既定のフォルダを使っているプロジェクトは、フォルダを `Assets/DIecastMolds` へ（`.meta` ごと）移すか、Project Settings で旧パスを指定する。生成物の場所 `Assets/SPELs-DIecast/Generated` は変えない。
- Project Settings で、Mold を置くフォルダが無いときに「フォルダを作成…」（確認ダイアログつき）で作れるようにした。「適用」でフォルダが無いときも、同じ確認を出す。断ると設定は変わらない。
- 置いた Mold の判定から、他の Prefab の入れ子になっている Prefab インスタンス（例: PlayerMock の中の psb）を除いた。これまでは外側の Prefab が Mold の置き場所にあると、入れ子の Prefab を置いた Mold と誤判定し、「スコープ型が未設定」で止まっていた。
- 置いた Mold の中に、Mold が Prefab の入れ子として入っているときは、移動先を示して止めるようにした。`MoldMetadata` が無いときのエラーを、スコープ型の未設定とは別のメッセージにした。

## 0.3.0

破壊的変更を含みます。移行手順は README の「0.2.x から 0.3.0 への移行」を参照してください。

- **Mold をシーンに置けるようにした。** 置いた Mold は、置いた位置のまま Root の子スコープとして起動する。置いた Mold の下の Mold は、最寄りの親 Mold の子スコープになる。置いた Mold はプールせず、Release で破棄する。非アクティブなら起動しない。
- **スコープ型を `MoldMetadata` が持つようにした（事前生成の保存形式 5）。** Inspector のプルダウンで選ぶ（`LifetimeObject` の派生型のみ）。
- **破壊的変更:** `SpawnerBuilder.Register<TScope>()` と `RegisterPooled<TScope>(max)`、`SpawnerInjector<TScope>` を廃止し、`Register()` と `RegisterPooled(max)`（`SpawnerInjector`）にした。スコープ型が未設定の Mold を `Factory` で生成するとエラーになる。
- `[MoldArgument(typeof(T))]` を追加した。スコープ型に引数の型を宣言し、Baker が `[Mold]` を付けた `Factory` の引数（戻り値の型を除く）と集合で照合する。過不足はエラー。Unity がシリアライズできない型も宣言できる（その Mold はシーンに置けない）。
- 置いた Mold の引数を、`MoldMetadata` の引数スロットに Inspector で入力する。実行時とプレビューで使い、すべて埋めないと再生・ビルドが止まる。
- Baker は、置いた Mold の一覧と親子を保存し、保存されない複製（`HideAndDontSave`）をシーンの部品から除く。IL2CPP で参照が切れないよう、スコープ型を `link.xml` に保存する。
- プレビューを、シーンに置いた複数の Mold に同時に重ねられるようにした。引数だけで依存が解決できる部品は引数の値で描く。複製はシーンに保存されず、保存の間は外れ、再生・コンパイルの前に破棄される。メニューに **SPELs-DIecast > Preview** を追加した。
- Basic サンプルを新しい書き方に更新した。

## 0.2.1

- Prefab モードのプレビューを Mold 単位にした。Mold ルートの「表示入力」で全 `IViewBindable` の入力を一覧し、プレビュー表示をトグルで切り替える。入力が None・初期値のままの部品は、何も変えず元の表示のままにする。
- 元の Prefab を編集すると、プレビューの複製が自動で描き直されるようにした（元の階層のシリアライズ内容が変わったときだけ）。Prefab の保存（Auto Save を含む）ではプレビューをオフにせず、保存後に描き直す。
- Inspector の「表示入力」を部品ごとに開閉できるようにし、入力が無いときは「表示入力 (0)」だけを示す。Inspector の並びは 表示入力 → 部品 → Factory → Mold。部品は「クラス名」のプルダウンと同じ行に参照先のスクリプト表示を並べ、中はインターフェイスの列挙だけにした。

## 0.2.0

再生成が必要: 事前生成の保存形式を 4 に更新した。0.1.0 から更新したら、**SPELs-DIecast > Rebuild open scenes** を実行してシーンを保存する。

- `IViewBindable` と `ViewBinding.Of` を追加した。表示に使う値を取得する `source` と、値を UI に反映する `update` を登録する（値は1〜3個）。
- `MoldMetadata` の Inspector をツリー表示にした。部品、Factory、参照先の Mold をたどれる。`DIecast.*` のインターフェイスを持たない部品は一覧に出さない（Missing は残す）。
- Prefab モードのプレビューを Scene ビューへ反映するようにした。Prefab に保存されない複製を元と同じ親の兄弟に置き、元は Scene ビュー上でだけ隠す。入力値は Mold の Editor 用データに保存する。
- Mold Inspector の確認用シーンと Prefab を、開発用プロジェクトに追加した。
- 0.2.0 のタグ時点のパッケージ README は、保存形式を 3 と書いていた。正しくは 4 で、0.2.1 で直した。

## 0.1.0

- AetherAlmachina の SPELs-DIecast をパッケージとして切り出した最初の版。
- アセンブリを `DIecast.Runtime` と `DIecast.Editor` に分けた。
- Mold を置くフォルダを `ProjectSettings/SPELs-DIecast.json` と Project Settings で変えられるようにした（既定 `Assets/SPELs-DIecast/Prefabs`）。
- 生成物（シーンごとのカタログ）の場所を `Assets/SPELs-DIecast/Generated` に固定した。
- Samples に Basic を追加した。
- `record` と `init` に必要な `IsExternalInit` を `DIecast.Runtime` で定義した（パッケージ化で、ゲーム側の定義が見えなくなったため）。
- Mold を置くフォルダが無くても Play やビルドを止めないようにした（導入直後は必ず無いため）。
- link.xml の `assembly` 要素が重複して出力されていたのを直した。
- MIT ライセンスを追加した。
