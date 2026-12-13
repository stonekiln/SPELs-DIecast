# Input System 連携 リファレンス

新 Input System（`com.unity.inputsystem`）の Action を、SPELs-DIecast のイベント（`EventPort`）と使用期間（`UsageLifetime`）につなぐ機能です。**実験的**で、Unity での確認は仮想デバイスの範囲です（未検証は末尾）。

## 有効になる条件

`com.unity.inputsystem` が入っているプロジェクトでだけコンパイルされます（asmdef の `versionDefines` が `DIECAST_INPUT_SYSTEM` を定義）。入っていなければ、何も有効になりません。UI ゲートは、さらに `com.unity.ugui` が要ります（`DIECAST_UGUI`）。

## 機能と、外し方

機能は asmdef で分けてあるので、不要な機能はフォルダごと消せます。

| 機能 | 場所 | 消すと | 依存 |
|---|---|---|---|
| 貸出・排他・優先順位・橋渡し・スコープ部品（核） | `Runtime/InputSystem` | 連携全体がなくなる | Input System |
| UI ゲート | `Runtime/InputSystem.UI` | クリックの貫通の対策がなくなる | 核、uGUI |
| 優先順位の Inspector・重なるキー表示・イベント生成 | `Editor/InputSystem` | Editor の補助がなくなる（実行時は動く） | 核 |

## 部品の一覧

| 型 | 役割 |
|---|---|
| `InputMapLeases` | Map を「貸出」で有効にする本体。資産を複製して持つ。DI で注入して使う |
| `InputSystemHost` | Inspector で **Action 資産**と**優先順位**を設定する部品（Mold の子に付ける） |
| `InputSystemLifetime` | すぐ使えるスコープ型。貸出と Host を DI に登録する |
| `InputMapRequester` | Inspector に書いた Map を、使用期間のあいだ借りる部品（排他かどうかの印つき） |
| `InputActionBridge.Publish` | Action の started / performed / canceled を `EventPort` へ流す（`InputMapLeases.Subscribe` の薄い包み。EventPort を使わない購読は `Subscribe` を直接使う） |
| `InputPhase` | `Started` / `Performed` / `Canceled`。Hold などの Interaction で意味が変わるので潰さない |
| `InputMapPriority` | Map の優先順位の一覧（ScriptableObject）。**数値でなく並び順**で表す |
| `IInputPressFilter` | 押下の開始時に、その押下を通さないかを決める口 |
| `UiPressFilter` / `InputUiGate` | UI の上で始まったポインター操作を通さない（クリックの貫通の対策） |
| `InputEventGenerator`（Editor） | `.inputactions` から record・登録・橋渡し・スコープ型を生成する |

## はじめかた

1. `.inputactions` を作り、Assets > SPELs-DIecast > **Generate Input Events** を実行する（`<名前>InputEvents.cs`・`<名前>InputBridge.cs`・`<名前>InputLifetime.cs` ができる。MonoBehaviour は Prefab に保存するので、型ごとに別ファイル。名前空間は資産ごとに `<ルート>.<名前>Input` となり、別の資産に同名の Map・Action があってもぶつからない。`.inputactions` を直すと自動で作り直される）。
2. Mold の Prefab を作り、`MoldMetadata` のスコープ型で、生成された `<名前>InputLifetime` を選ぶ。
3. 子の GameObject に `InputSystemHost`（資産を設定）、生成された `<名前>InputBridge`、`InputMapRequester` を付ける。Requester の Action Reference に Host と同じ資産を指定すると、借りる Map 名を一覧から選べる。
4. 入力を使うスコープ（Stage など）を、この Mold の子に置く。そこから `EventPort<GameplayConfirmInputEvent>` などを注入して購読する。

生成の対象は、Button 型（位相だけ）と、Value 型で `expectedControlType` が Axis・Integer・Vector2・Vector3 のもの。PassThrough と型の決まらない Value は生成せず、警告を出します（手書きの橋渡しで扱う）。複数の Map で同じバインドパスが見つかると、生成時に Map 名とパスを Console に表示します。

## 規則

- **貸出は参照カウント。** 同じ Map を複数の借り手が借りてよく、最後の1件が返ると Disable します（Input System の Enable は数えないので、数えるのは貸出の側）。
- **共有か排他か。** 排他で借りると、有効なのは最後に借りた1つだけで、それ以外（共有の借り手を含む）は返されるまで一時停止します。返すと前の状態に戻ります。排他に優先度は付けません。
- **優先順位は、同じコントロールを bind した Map 同士のときだけ効く。** 上位の Map が有効で、同じコントロールを bind しているなら、その押下は上位だけが受けます。重ならないキーは下位にも届きます。
- **押下の持ち主は、押した瞬間に決まり、離すまで変わらない。** 途中で上位の Map が外れても、その押下は下位へ流れません。**貸出が変わったあとは、押し直す必要があります**（ゲーム側で、貸出が変わる契機を押し直しの合図にする）。
- **貸出より前から押していたキーの初期通知は流さない。** Enable の次の Update に出る「押しっぱなしの初期状態」の通知を、コントロール単位で捨てます。
- **終了の順序。** 橋渡しの購読を先に、貸出を最後に登録します（`InputMapRequester` は、使用の全購読が済んだ後に貸出するので自動でそうなります）。解除は登録順なので、購読の解除 → Disable の順になり、終了処理中の購読者へ canceled が届きません。
- **各 Action は1回だけ購読して配る。** 押下の持ち主の判定は Action ごとに1回で、同じ Action を何か所で購読しても同じ結果が届きます。canceled は、押下を受けた購読者にだけ届きます。PassThrough は離しの通知が無いので、通知ごとに判定します。
- **Map の Enable/Disable は、Input System の更新の最中なら更新の後まで待つ。** コールバックの中で貸出を返しても、同じ押下の間は有効な Map の集合が変わらないので、下位の Map へ漏れません。
- **MonoBehaviour は1クラス1ファイル。** Prefab に保存するための Unity の制約です（生成物も、サンプルも、この形です）。
- **資産は複製して持つ。** 元の資産を直接 Enable すると、EventSystem の入力モジュールなどと有効状態が共有されます。
- **Interaction と連続値は Input System に任せる。** ここで渡すのは位相と、通知時点の値のコピーだけです。R3 は、受け取った後の合成・絞り込みに使います。

## 実用例

### 1. 戦闘中だけ有効にする（スコープの寿命に合わせる）

Stage のスコープの使用期間に Map を合わせます。Stage に `InputMapRequester`（Maps = `Gameplay`）を付けるだけで、Stage の使用が始まると有効、終わると無効になります。

### 2. ポーズ・ダイアログ（排他）

ポーズ画面の `InputMapRequester` に Maps = `Pause`、**exclusive** を付けます。ポーズの間は Gameplay が一時停止し、閉じると戻ります。戻ったとき、押しっぱなしのキーは捨てられるので、もう一度押してもらいます。ダイアログの上にさらにダイアログを出すと、最後のものが有効で、閉じると前のダイアログに戻ります。

### 3. 同じキーを、メニューとゲームプレイの両方が使う（優先順位）

`InputMapPriority` を作り（Create > SPELs-DIecast > Input Map Priority）、Action 資産を指定して並べます。

```
#1 Menu       ← 優先
#2 Gameplay
```

Inspector は、同じキーを bind している Map の組を「Menu > Gameplay  <Keyboard>/enter」のように示します。Host の **Priority**（優先順位）に設定すると、メニューが開いている間、Enter はメニューだけに届き、Space（Gameplay だけが使うキー）は Gameplay に届き続けます。完全に止めたいときは、例 2 の排他にします。

### 4. UI の上のクリックを Gameplay に通さない

Map にマウスの左ボタンを bind している場合（地面クリックで移動など）、UI のボタンを押したクリックも Action に届いてしまいます。`InputUiGate` を、貸出を持つスコープの子に付けます。クリックを受ける UI の上で始まったクリックは、離すまで通りません。キーボード・ゲームパッドの入力には影響しません。

### 5. ゲーム側の入力の意図へ写す（AetherAlmachina の場合）

橋渡しが出すのは、入力の事実（`GameplayConfirmInputEvent`）です。ゲームの意図（カードを使う）への写しは、ゲーム側で行います。

```csharp
confirmEvents
    .Where(input => input.Phase == InputPhase.Performed)
    .Subscribe(_ => cardInvokeEvents.OnNext(new CardInvokeEvent()))
    .AddTo(context.Lifetime);
```

### 6. R3 で合成する

`using System;` と `using R3;` を指定します。たとえば、別々の入力ストリームが同じ型の決定イベントを出す場合は、`Observable.Merge` でまとめられます。`canConfirm` は決定が可能かを表す初期値付きの `BehaviorSubject<bool>` です。R3 1.3.1 で次のように合成できます。

```csharp
Observable.Merge(keyboardConfirmEvents, gamepadConfirmEvents)
    .Where(input => input.Phase == InputPhase.Performed)
    .WithLatestFrom(canConfirm, (_, allowed) => allowed)
    .Where(allowed => allowed)
    .ThrottleFirst(TimeSpan.FromMilliseconds(200))
    .Subscribe(_ => cardInvokeEvents.OnNext(new CardInvokeEvent()))
    .AddTo(context.Lifetime);
```

許可された最初の決定を即時に流し、続く 200 ms の決定を抑えます。1 つの Action にキーボードとゲームパッドを両方 bind する場合は、その Action のイベントをそのまま使えます。長押しやダブルタップの認識は Input System の Interaction で設定します。

## 自分で橋渡しを書く

生成を使わず、1つの Action だけを流すなら:

```csharp
public void Subscribe(SubscriptionContext context)
{
    InputActionBridge.Publish(leases, leases.Find("Gameplay/Confirm"), confirmEvents,
        (phase, _) => new ConfirmInputEvent(phase)).AddTo(context.Lifetime);
}
```

`leases` は `resolver.Inject(out leases)` で受け取ります。`CallbackContext` はコールバック中しか有効でないので、値は `create` の中でコピーします。

## 未確認・制限

- Unity での確認は、仮想デバイス（`InputTestFixture`）と PlayMode の範囲です。実機のマウス・タッチ・パッド、IL2CPP のビルドは未検証です。
- UI ゲートは、同じフレームの「移動と押下」でも使えるよう `EventSystem.RaycastAll` で判定します。入力欄にフォーカスがある間のホットキーの扱いは、ゲーム側で決めてください（この機能は扱いません）。
- ポインターの位置が絡む入力（ホバー・ドラッグ）は、EventSystem（`ObservableEventTrigger`）に任せ、Map には入れない方針です。
