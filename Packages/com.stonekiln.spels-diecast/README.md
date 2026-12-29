# SPELs-DIecast

![SPELs-DIecast: Scopes, Prefabs, Events, Lifetimes](https://raw.githubusercontent.com/stonekiln/SPELs-DIecast/main/branding/cover.png)

**English** | [日本語](#日本語)

> **Documentation lives on the [Reference site](https://stonekiln.github.io/SPELs-DIecast_Reference/en/)**. This README covers installing and updating the package only.

---

## English

A Unity framework built on VContainer (DI) and R3 (events): per-instance scopes, prefab pre-baking with factories, typed event messaging, and usage lifetimes with pooling. The name comes from **S**copes, **P**refabs, **E**vents and **L**ifetimes (SPEL); *DIecast* combines dependency injection (DI) with die casting.

| Pillar | Namespace | What it gives you |
|---|---|---|
| Scopes | `DIecast.Scopes` | A DI scope per instance (`LifetimeObject`), with registration and injection of the components inside it |
| Prefabs | `DIecast.Prefabs` | Prefabs baked as Molds, spawned through typed `Factory` / `PooledFactory` with arguments |
| Events | `DIecast.Events` | Typed event messaging inside a scope with `EventPort<T>` and `EventObject` |
| Lifetimes | `DIecast.Lifetimes` | Per-usage subscription lifetime (`UsageLifetime`), usage start/end, and pooling |

### The API is still evolving

This package is in active development, **and further feature additions and changes are expected. Some are API changes** (renamed or reorganized public types and members). Please keep the following in mind.

- Releases follow [SemVer](https://semver.org/) from 1.0.0. A change that breaks compatibility goes into a new major version, and every release is described in the [CHANGELOG](https://github.com/stonekiln/SPELs-DIecast/blob/main/Packages/com.stonekiln.spels-diecast/CHANGELOG.md), including whether you need to regenerate Molds or change your code.
- **Pin an exact version** (for example `"2.0.0"`) and read the CHANGELOG before you update. Published versions are never moved or deleted.
- The Input System integration is experimental.
- Documentation is written for the current version. Behavior of 0.x releases is not documented here; if you must look at one, use the [0.6.1 tag](https://github.com/stonekiln/SPELs-DIecast/tree/0.6.1) (history only).

### Requirements

- Unity 6000.3 or later
- VContainer 1.19.0 (`jp.hadashikick.vcontainer`)
- R3 1.3.1 (`org.nuget.r3`)

The library itself does not use R3.Unity (`com.cysharp.r3`). If your own code uses operators that depend on Unity time or frames, such as `Observable.Interval`, install `com.cysharp.r3` as well.

#### Tested versions

| Unity | VContainer | R3 | What was checked |
|---|---|---|---|
| 6000.3.5f2 | 1.19.0 | 1.3.1 | EditMode and PlayMode tests, Windows IL2CPP build |
| 6000.4.9f1 | 1.19.0 | 1.3.1 | EditMode and PlayMode tests (no Player build) |

A version that is not listed has not been tested; it does not mean that it fails. VContainer's source generator has no effect on `Injection`; it only affects constructors of classes registered with `Register<T>`. If you use it, put it under `Assets/`.

### Install

#### From OpenUPM (recommended)

Add the OpenUPM registry and the dependency to `Packages/manifest.json`. VContainer and R3 are also resolved from OpenUPM, so the same registry is enough (a package's dependencies are not resolved without the registry settings in your project).

```json
{
  "dependencies": {
    "com.stonekiln.spels-diecast": "2.0.0"
  },
  "scopedRegistries": [
    {
      "name": "OpenUPM",
      "url": "https://package.openupm.com",
      "scopes": [
        "com.stonekiln",
        "org.nuget",
        "jp.hadashikick.vcontainer",
        "com.cysharp"
      ]
    }
  ]
}
```

In the Unity Editor you can register the same four scopes (including `com.stonekiln`) under Edit > Project Settings > Package Manager > Scoped Registries, then install SPELs-DIecast from Window > Package Manager > **My Registries**.

#### From a Git URL

If you cannot use OpenUPM, reference a GitHub tag directly. You need the same `scopedRegistries` as above (without the `com.stonekiln` scope).

```json
"com.stonekiln.spels-diecast": "https://github.com/stonekiln/SPELs-DIecast.git?path=/Packages/com.stonekiln.spels-diecast#2.0.0"
```

The repository is public, so no authentication is needed. `?path=` is the package folder inside the repository and `#2.0.0` is the version tag. In Package Manager, **+** > **Install package from git URL** accepts the same URL.

#### Which reference to use

| Reference | When | How to update |
|---|---|---|
| OpenUPM (`"2.0.0"`) | Normal use. Reproducible, and Package Manager shows newer versions | **Update** in Package Manager |
| Git URL tag (`#2.0.0`) | When OpenUPM is unavailable | Edit the tag in the manifest |
| Git URL `#main` | Trying the latest alongside development | Update in Package Manager, or delete the lock entry |

A Git URL `#main` does not follow `main` by itself: Unity records the resolved commit in `Packages/packages-lock.json` (`hash`) and keeps it until you update.

### Update

1. Read the [CHANGELOG](https://github.com/stonekiln/SPELs-DIecast/blob/main/Packages/com.stonekiln.spels-diecast/CHANGELOG.md) first. A release that needs regeneration says so at the top.
2. **OpenUPM**: press **Update** for SPELs-DIecast under **My Registries** in Package Manager, or edit the version in the manifest. **Git URL tag**: change the text after `#`. **Git URL `#main`**: update in Package Manager; if nothing appears, delete the `com.stonekiln.spels-diecast` block (including `hash`) from `Packages/packages-lock.json` and let Unity resolve again.
3. Commit `manifest.json` and `packages-lock.json` together.
4. Open the target scenes and run **SPELs-DIecast > Rebuild open scenes**, then save the scenes.

Available versions are listed on the [OpenUPM page](https://openupm.com/packages/com.stonekiln.spels-diecast/) and in the repository's Tags.

#### Regeneration and notable changes (1.0.0 and later)

The saved format of baked Molds is **6**. It was 5 from 1.0.0 to 1.3.0, so **updating to 1.4.0 requires regeneration**: open the target scenes, run **SPELs-DIecast > Rebuild open scenes**, and commit the scenes and the changed prefabs. The CHANGELOG states "regeneration required" whenever the format changes.

- **1.1.0**: a newly spawned Mold is created inactive, so its components' `Awake` runs at the display step (after injection, view update and subscription). Code that assumed `Awake` runs before injection must be reviewed.
- **1.1.2**: exception and Console messages are English only and carry an ID such as `SPELS0007` and a link to an explanation page. If your tests or log monitoring match Japanese message text, match the ID instead.
- **1.1.3**: fixes a compile error in 1.1.2 that occurs when the Input System package (`com.unity.inputsystem`) is installed (`CS0122`: `SpelsMessage` is inaccessible). **If you use 1.1.2, update to 1.1.3.**
- **1.1.4**: depends on VContainer 1.19.0 (if your manifest references `jp.hadashikick.vcontainer` directly, set it to 1.19.0). Spawning uses fewer call levels, which mainly matters while diagnostics are on. A Player build that is not a Development Build now warns (`SPELS0098`) if diagnostics are on. No regeneration or code changes are needed.
- **1.2.0**: adds Mold checking (**Validate Molds**, headless `MoldBatch`), a configurable generated folder, runtime statistics and optional AI output. No regeneration is needed. `MoldBaker.GeneratedRoot` changed from a constant to a property; if you used it where a constant is required (such as an attribute argument), use `MoldSettings.DefaultGeneratedRoot`.
- **1.3.0**: fewer allocations per use and fewer input rebuilds; adds `IOwnershipTracker` and deprecates `LifetimeOwnership` and `ChildObjects`. No regeneration is needed.
- **1.4.0**: **regeneration required** (format 6). A scope type that does not override `Register` now registers its components automatically, and instances made by a `Factory` end when the spawner's GameObject is destroyed. Adds the option to use a Mold's root as the scope, `MoldAuthoring`, `PooledFactory.ActiveCount`/`IdleCount`/`EndAll`/`Prewarm`, `DIecast.Testing` and a Shooting sample. Deprecates `LifetimePool` and `LifetimePoolStorage`.
- **1.5.0**: deprecates every type and member that stops being public in 2.0.0, and adds replacements (`ComponentTestHost`, `MoldTestHost.WithCatalog`, `MoldAuthoring.RebuildOpenScenes`/`PrepareBuild`). To move to 2.0.0, first clear the warnings on 1.5.0. No regeneration is needed.
- **2.0.0**: removes the deprecated types and members from the public API, makes every `Factory` instance use the Mold root as its scope, and adds `IEventSource<T>`. No code changes are needed if 1.5.0 shows no deprecation warnings. No regeneration is needed.

Updating from a 0.x release: see the [0.6.1 tag's CHANGELOG](https://github.com/stonekiln/SPELs-DIecast/blob/0.6.1/Packages/com.stonekiln.spels-diecast/CHANGELOG.md) and the Reference site's [API & migration page](https://stonekiln.github.io/SPELs-DIecast_Reference/api-and-changelog).

### First steps

Import the **Basic** sample from the package's Samples in Package Manager and follow its README: it uses one scope, one event and one Mold to print a greeting to the Console. The **Shooting** sample adds pooling, parent and child scopes, and time advanced from outside. With the new Input System, the **InputSystem** sample and the [Input System guide](https://github.com/stonekiln/SPELs-DIecast/blob/main/Packages/com.stonekiln.spels-diecast/Documentation~/en/InputSystem.md) show how to connect Actions to events (experimental). The Reference site's [Getting Started](https://stonekiln.github.io/SPELs-DIecast_Reference/getting-started) is the full walkthrough.

### Project settings

- **Mold folder**: `Assets/DIecastMolds` by default. Change it in **Project Settings > SPELs-DIecast** or in `ProjectSettings/SPELs-DIecast.json` (`{ "prefabRoot": "Assets/MyGame/Molds" }`, a folder under `Assets`). Commit the file. After changing it, run **SPELs-DIecast > Rebuild open scenes**.
- **Generated data**: `Assets/SPELs-DIecast/Generated` by default. Change it with `generatedRoot` in **Project Settings > SPELs-DIecast**; existing catalogs are moved and keep their GUIDs. Scenes reference it, so **commit it**. If your `.gitignore` excludes `Assets` subfolders, add the matching exception.
- Do **not** enable Disable Scene Reload in Enter Play Mode Settings (Play will stop). Reload Domain is optional.
- Do **not** set SPELs-DIecast's `RootLifetimeScope` as the Root Lifetime Scope in VContainer's `VContainerSettings`; validation stops if you do.
- Events are `record`s. `DIecast.Runtime` defines `System.Runtime.CompilerServices.IsExternalInit` publicly, so assemblies that reference it do not need their own copy. If another assembly also defines it publicly, an assembly that references both stops with `CS0518` when it uses `record` or `init`. The bundled source generator adds an internal definition to such an assembly. If you remove the generator, add this file to the assembly that stops: `namespace System.Runtime.CompilerServices { internal static class IsExternalInit { } }`
- **Create Molds from code or generate scripts**: see [Authoring.md](https://github.com/stonekiln/SPELs-DIecast/blob/main/Packages/com.stonekiln.spels-diecast/Documentation~/en/Authoring.md).
- **Check Molds**: **SPELs-DIecast > Validate Molds**, or `-executeMethod DIecast.Editor.MoldBatch.Validate` without the Editor window. See [Batch.md](https://github.com/stonekiln/SPELs-DIecast/blob/main/Packages/com.stonekiln.spels-diecast/Documentation~/en/Batch.md).
- Messages and Editor UI are English. Japanese explanations of each message ID are on the Reference site's [errors](https://stonekiln.github.io/SPELs-DIecast_Reference/errors) page.

### Diagnostics: off by default in Players

VContainer's diagnostics (**Enable Diagnostics** in `VContainerSettings`) record a stack trace for every registration so the Diagnostics window can show them. It is a development aid, and it costs time in every scope SPELs-DIecast creates: in our Release (IL2CPP) measurements the cost grew in proportion to the number of registrations, at about 60 µs per registration (the value depends on your machine and project).

- Leave **Enable Diagnostics** off for builds you ship. A new `VContainerSettings` has it off.
- Nothing turns it off for you when you build. If it is on and the build is not a **Development Build**, SPELs-DIecast writes a warning (`SPELS0098`) to the Console during the build. It only tells you: your settings are not changed and the build continues.
- Turn it on only while you use the Diagnostics window, and check the Development Build box if you profile a Player with it on.

### Documentation

Concepts, each feature, the API and migration notes are on the **[Reference site](https://stonekiln.github.io/SPELs-DIecast_Reference/)**. The package also ships a one-page [contract](https://github.com/stonekiln/SPELs-DIecast/blob/main/Packages/com.stonekiln.spels-diecast/Documentation~/en/Contract.md) and a few short documents under `Documentation~`. For AI tools, a single-file version is available as [llms-full.txt](https://stonekiln.github.io/SPELs-DIecast_Reference/llms-full.txt). The Reference's main text is currently in Japanese, with an English portal; a full English translation is planned.

### Status and license

Tests are not shipped in the package; they live in the development project in the same repository (`Assets/Tests`). Licensed under MIT ([LICENSE](https://github.com/stonekiln/SPELs-DIecast/blob/main/LICENSE)). To report a vulnerability, see [SECURITY.md](https://github.com/stonekiln/SPELs-DIecast/blob/main/SECURITY.md).

---

## 日本語

VContainer（DI）と R3（イベント）の上に、Unity の個体ごとのスコープ・Prefab の事前生成と Factory・型付きイベント通信・使用期間とプーリングを載せたフレームワークです。名前は Scopes、Prefabs、Events、Lifetimes の頭文字（SPEL）に由来し、「スペルズ」と読みます。DIecast は、依存性注入（DI）と、金型（die）で形を作る鋳造（cast）を合わせた名前です。

| 柱 | 名前空間 | できること |
|---|---|---|
| Scopes | `DIecast.Scopes` | 個体ごとの DI スコープ（`LifetimeObject`）と、スコープ内の Component の登録・注入 |
| Prefabs | `DIecast.Prefabs` | Prefab を Mold として事前生成し、引数付きの `Factory` / `PooledFactory` で個体を作る |
| Events | `DIecast.Events` | `EventPort<T>` と `EventObject` による、スコープ内の型付きイベント通信 |
| Lifetimes | `DIecast.Lifetimes` | 使用ごとの購読の寿命（`UsageLifetime`）、使用開始・終了、プーリング |

> 使い方・概念・各機能・API と移行の説明は、**[リファレンスサイト](https://stonekiln.github.io/SPELs-DIecast_Reference/)が主**です。この README は、導入と更新の案内です。

### API は今後も変わります

このパッケージは開発の途中にあり、**今後も機能の追加や変更が多くあります。API の変更（公開する型やメンバーの名前・構成の見直し）も予定しています。** 次の点に注意してください。

- 1.0.0 から [SemVer](https://semver.org/lang/ja/) に従います。互換を壊す変更は新しい major 版で出し、各版の [CHANGELOG](https://github.com/stonekiln/SPELs-DIecast/blob/main/Packages/com.stonekiln.spels-diecast/CHANGELOG.md) に、再生成やコードの修正が要るかを書きます。
- **版を固定して**（例: `"2.0.0"`）導入し、更新の前に CHANGELOG を読んでください。公開済みの版は動かさず、削除もしません。
- Input System 連携は実験的です。
- ドキュメントは現行の版を基準に書いています。0.x の説明はここには載せません。どうしても見る場合は、[0.6.1 のタグ](https://github.com/stonekiln/SPELs-DIecast/tree/0.6.1)を履歴として参照してください。

### 要件

- Unity 6000.3 以降
- VContainer 1.19.0（`jp.hadashikick.vcontainer`）
- R3 1.3.1（`org.nuget.r3`）

ライブラリ自体は R3.Unity（`com.cysharp.r3`）を使いません。ただし、`Observable.Interval` のように Unity の時間・フレームを基準にする演算子をあなたのコードで使うなら、`com.cysharp.r3` も入れてください。

#### 確認した版

| Unity | VContainer | R3 | 確認したこと |
|---|---|---|---|
| 6000.3.5f2 | 1.19.0 | 1.3.1 | EditMode・PlayMode のテスト、Windows の IL2CPP ビルド |
| 6000.4.9f1 | 1.19.0 | 1.3.1 | EditMode・PlayMode のテスト（Player のビルドは未確認） |

この表にない版は、動かないという意味ではなく、確認していないという意味です。VContainer のソース生成器は、`Injection` には効きません（効くのは、`Register<T>` で登録したクラスのコンストラクターだけです）。使う場合は `Assets/` に置いてください。

### インストール

#### OpenUPM から導入する（標準）

`Packages/manifest.json` に、OpenUPM のレジストリと依存の宣言を足します。VContainer と R3 も OpenUPM から入るので、同じレジストリで足ります（パッケージの依存は、プロジェクト側のレジストリ設定がないと解決されません）。

```json
{
  "dependencies": {
    "com.stonekiln.spels-diecast": "2.0.0"
  },
  "scopedRegistries": [
    {
      "name": "OpenUPM",
      "url": "https://package.openupm.com",
      "scopes": [
        "com.stonekiln",
        "org.nuget",
        "jp.hadashikick.vcontainer",
        "com.cysharp"
      ]
    }
  ]
}
```

Unity エディターからは、Edit > Project Settings > Package Manager の Scoped Registries に、同じ内容（`com.stonekiln` を含む4つのスコープ）を登録し、Window > Package Manager の **Packages: My Registries** から SPELs-DIecast を Install しても導入できます。

#### Git URL から導入する

OpenUPM を使えないときは、GitHub のタグを直接参照できます。`scopedRegistries` は、上と同じものが要ります（`com.stonekiln` のスコープは不要）。

```json
"com.stonekiln.spels-diecast": "https://github.com/stonekiln/SPELs-DIecast.git?path=/Packages/com.stonekiln.spels-diecast#2.0.0"
```

リポジトリは公開（public）なので、認証なしで解決されます。`?path=` はリポジトリ内のパッケージの場所、`#2.0.0` は版のタグです。Window > Package Manager の **+** > **Install package from git URL** に、同じ URL（`#` の後ろも含む）を貼っても導入できます。

#### 参照先の選び方

| 参照先 | 向いている場面 | 更新のしかた |
|---|---|---|
| OpenUPM（`"2.0.0"`） | 通常の利用。版が変わらないので、再現できる。Package Manager に新しい版が表示される | Package Manager の **Update** |
| Git URL のタグ（`#2.0.0`） | OpenUPM を使えないとき | manifest のタグを書き換える |
| Git URL の `#main` | 開発と並行して、最新を試すとき | Package Manager の更新か、ロックの削除 |

Git URL の `#main` は「常に最新」ではありません。Unity は参照先を、解決した時点のコミット ID にして `Packages/packages-lock.json`（`hash`）に記録し、更新するまで動かしません。

### 更新する

1. 先に [CHANGELOG](https://github.com/stonekiln/SPELs-DIecast/blob/main/Packages/com.stonekiln.spels-diecast/CHANGELOG.md) を読みます。再生成が要る版は、先頭にそう書いてあります。
2. **OpenUPM**: Package Manager の **My Registries** で SPELs-DIecast の **Update** を押すか、manifest の版を書き換えます。**Git URL のタグ**: `#` の後ろを新しいタグに書き換えます。**Git URL の `#main`**: Package Manager で更新します。出ないときは、`Packages/packages-lock.json` の `com.stonekiln.spels-diecast` のエントリ（`hash` を含むブロック全体）を削除し、Unity に再解決させます。
3. `manifest.json` と `packages-lock.json` を、まとめてコミットします。
4. 対象シーンを開いて **SPELs-DIecast > Rebuild open scenes** を実行し、シーンを保存します。

導入できる版は、[OpenUPM のページ](https://openupm.com/packages/com.stonekiln.spels-diecast/)と、リポジトリの Tags で確認できます。

#### 再生成と主な変更（1.0.0 以降）

事前生成した Mold の保存形式は **6** です。1.0.0 から 1.3.0 までは 5 だったので、**1.4.0 へ上げるときは再生成が必要です**。対象のシーンを開いて **SPELs-DIecast > Rebuild open scenes** を実行し、シーンと、変わった Prefab をコミットしてください。保存形式が変わる版は、CHANGELOG に「再生成が必要」と書きます。

- **1.1.0**: 新規生成の Mold は非 active で作るので、そのコンポーネントの `Awake` は、表示の段階（注入・UpdateView・購読のあと）で走ります。注入より前に `Awake` が走ることを前提にしたコードは見直してください。
- **1.1.2**: 例外と Console のメッセージが英語だけになり、`SPELS0007` のような ID と解説ページへのリンクが付きます。日本語の語句でメッセージを調べているテストやログの監視は、ID で調べる形に直してください。
- **1.1.3**: Input System（`com.unity.inputsystem`）が入っているプロジェクトで、1.1.2 がコンパイルできない不具合（`CS0122`: `SpelsMessage` にアクセスできない）を直しました。**1.1.2 を使っている場合は、1.1.3 に上げてください。**
- **1.1.4**: 依存の VContainer が 1.19.0 になりました（manifest に `jp.hadashikick.vcontainer` を直接書いている場合は 1.19.0 に揃えてください）。個体生成の呼び出しの段を減らしました（効くのは主に診断が on のときです）。診断が on のまま Development Build でない Player をビルドすると、警告（`SPELS0098`）が出ます。再生成もコードの修正も要りません。
- **1.2.0**: Mold の検査（**Validate Molds**、画面なしの `MoldBatch`）、生成先の設定、実行時の統計、任意の AI 向け出力を足しました。再生成は要りません。`MoldBaker.GeneratedRoot` が定数からプロパティになりました。定数が要る場所（属性の引数など）で使っている場合は、`MoldSettings.DefaultGeneratedRoot` に替えてください。
- **1.3.0**: 使用ごとの割当と入力の作り直しを減らしました。`IOwnershipTracker` を足し、`LifetimeOwnership` と `ChildObjects` を非推奨にしました。再生成は要りません。
- **1.4.0**: **再生成が必要です**（保存形式 6）。`Register` を上書きしていないスコープ型は、部品を自動登録します。`Factory` で作った個体は、生成元の GameObject が破棄されると片付きます。Mold のルートをスコープにする指定、`MoldAuthoring`、`PooledFactory` の `ActiveCount`・`IdleCount`・`EndAll`・`Prewarm`、`DIecast.Testing`、サンプル Shooting を足しました。`LifetimePool` と `LifetimePoolStorage` は非推奨です。
- **1.5.0**: 2.0.0 で公開をやめる型とメンバーのすべてに非推奨の予告を付け、代わり（`ComponentTestHost`、`MoldTestHost.WithCatalog`、`MoldAuthoring.RebuildOpenScenes`・`PrepareBuild`）を足しました。2.0.0 へは、1.5.0 で警告を 0 にしてから上げます。再生成は要りません。
- **2.0.0**: 非推奨にした型とメンバーを公開から外し、`Factory` の個体は常に Mold のルートをスコープにします。`IEventSource<T>` を足しました。1.5.0 で非推奨の警告が 0 なら、コードの修正は要りません。再生成は要りません。

0.x から更新するときは、[0.6.1 タグの変更履歴](https://github.com/stonekiln/SPELs-DIecast/blob/0.6.1/Packages/com.stonekiln.spels-diecast/CHANGELOG.md)と、リファレンスサイトの[API・移行](https://stonekiln.github.io/SPELs-DIecast_Reference/api-and-changelog)を参照してください。

### 最初の一歩

Package Manager の SPELs-DIecast で Samples の **Basic** を Import し、同梱の README の手順に従ってください。スコープ、イベント、Mold を1つずつ使って、Console にあいさつを出せます。Samples の **Shooting** は、プール、親子のスコープ、外から進める時間を使う例です。新 Input System を使うプロジェクトでは、Samples の **InputSystem** と [Input System の解説](https://github.com/stonekiln/SPELs-DIecast/blob/main/Packages/com.stonekiln.spels-diecast/Documentation~/ja/InputSystem.md)で、Action をイベントへつなぐ連携を使えます（実験的）。全体の手順は、リファレンスサイトの [Getting Started](https://stonekiln.github.io/SPELs-DIecast_Reference/getting-started) にあります。

### プロジェクトの設定

- **Mold を置くフォルダ**: 既定は `Assets/DIecastMolds` です。**Project Settings > SPELs-DIecast** か `ProjectSettings/SPELs-DIecast.json`（`{ "prefabRoot": "Assets/MyGame/Molds" }`、`Assets` の下のフォルダ）で変えます。設定ファイルはコミットしてください。変えたあとは **SPELs-DIecast > Rebuild open scenes** を実行します。
- **生成物**: 既定は `Assets/SPELs-DIecast/Generated` です。**Project Settings > SPELs-DIecast** の `generatedRoot` で変えると、既存のカタログを GUID を保ったまま移します。シーンから参照されるので、**コミットしてください**。`.gitignore` で `Assets` の下を除外している場合は、置き場所に合わせて除外の例外を足します。
- Enter Play Mode Settings で Disable Scene Reload を有効にしないでください（再生が止まります）。Reload Domain は任意です。
- VContainer の `VContainerSettings` の Root Lifetime Scope に、SPELs-DIecast の `RootLifetimeScope` を設定しないでください。設定されていると検証が止まります。
- イベントは `record` で定義します。`DIecast.Runtime` が `System.Runtime.CompilerServices.IsExternalInit` を公開で定義しているので、`DIecast.Runtime` を参照するアセンブリは自前で定義する必要がありません。別のアセンブリも同じ型を public で定義していて、両方を参照するアセンブリでは、`record` や `init` が `CS0518` で止まります。同梱のソース生成器が、そのアセンブリに internal の定義を足します。生成器を外した場合は、止まったアセンブリに次の 1 行のファイルを足してください: `namespace System.Runtime.CompilerServices { internal static class IsExternalInit { } }`
- **コードから Mold を作る・スクリプトを生成する**: [Authoring.md](https://github.com/stonekiln/SPELs-DIecast/blob/main/Packages/com.stonekiln.spels-diecast/Documentation~/ja/Authoring.md) を参照してください。
- **Mold の検査**: **SPELs-DIecast > Validate Molds**、または画面なしで `-executeMethod DIecast.Editor.MoldBatch.Validate`。[Batch.md](https://github.com/stonekiln/SPELs-DIecast/blob/main/Packages/com.stonekiln.spels-diecast/Documentation~/ja/Batch.md) を参照してください。
- メッセージと Editor の画面の文言は英語です。各 ID の日本語の解説は、リファレンスサイトの [errors](https://stonekiln.github.io/SPELs-DIecast_Reference/errors) にあります。

### 診断は Player では off が標準

VContainer の診断（`VContainerSettings` の **Enable Diagnostics**）は、診断ウィンドウに表示するために、登録ごとにスタックトレースを集めます。開発中に使う機能で、SPELs-DIecast が作るスコープごとに時間がかかります。このプロジェクトの Release（IL2CPP）の測定では、時間は登録数に比例し、登録 1 個あたり約 60 µs でした（値は環境とプロジェクトで変わります）。

- 配布するビルドでは **Enable Diagnostics** を off にしておいてください。新しく作った `VContainerSettings` は off です。
- ビルドのときに自動で off にはなりません。on のまま **Development Build でない**ビルドをすると、SPELs-DIecast がビルド中に Console へ警告（`SPELS0098`）を出します。知らせるだけで、設定は変えず、ビルドも止めません。
- on にするのは診断ウィンドウを使うあいだだけにしてください。on のままで Player を計測するときは、Development Build にチェックを入れます。

### ドキュメント

概念・各機能・API・移行の説明は、**[リファレンスサイト](https://stonekiln.github.io/SPELs-DIecast_Reference/)**にあります。パッケージには、1 ページの[契約](https://github.com/stonekiln/SPELs-DIecast/blob/main/Packages/com.stonekiln.spels-diecast/Documentation~/ja/Contract.md)と短い文書も `Documentation~` に同梱しています。AI ツール向けに、全文を1つにまとめた [llms-full.txt](https://stonekiln.github.io/SPELs-DIecast_Reference/llms-full.txt) もあります。リファレンスの本文は現在日本語が中心で、英語は入口のページがあります（全文の英訳は予定です）。

### 現状とライセンス

テストはパッケージに含めていません。同じリポジトリの開発用 Unity プロジェクト（`Assets/Tests`）にあります。ライセンスは MIT です（[LICENSE](https://github.com/stonekiln/SPELs-DIecast/blob/main/LICENSE)）。脆弱性の報告は [SECURITY.md](https://github.com/stonekiln/SPELs-DIecast/blob/main/SECURITY.md) を参照してください。
