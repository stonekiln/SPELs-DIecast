# InputSystem サポートのサンプル（試作）

入力専用の Mold が Action Map を貸し出し、子孫のスコープが借りる形の見本です。貸出の仕組み（`InputMapLender`）はこのサンプル内の試作で、まだ SPELs-DIecast のパッケージには入っていません。

## 動かし方

1. Project Settings > Player > Active Input Handling を **Input System Package (New)** か **Both** にする（このリポジトリは `ProjectSettings.asset` を含まないので、手元で設定します）。
2. `InputDemo.unity` を開いて再生し、Game ビューをクリックする。
3. Console を見ながら操作する。

| 操作 | 結果 |
|---|---|
| Enter / 左クリック | Attack（Enter は Menu を開いている間、Submit にも届く） |
| WASD | Move |
| Tab | Menu を開く（Menu Map を借りる） |
| Escape | Menu を閉じる（Menu Map を返す） |

## 構成

| シーン上の配置 | スコープ型 | 部品 | 役割 |
|---|---|---|---|
| InputRoot（置いた Mold） | `InputRootScope` | `InputMapLender` | `InputDemo.inputactions` の複製を持ち、Map を貸す |
| └ Player（置いた子 Mold） | `InputDemoPlayerScope` | `InputDemoPlayer` | Gameplay を借りる。Menu を生成する |
| 　└ Menu（Factory で生成） | `InputDemoMenuScope` | `InputDemoMenu` | 使っている間だけ Menu を借りる |

Mold の Prefab は `Assets/DIecastMolds/InputDemo` にあります。

## 使う側の書き方

`Injection` で貸し手を受け取り、`Subscribe` で**購読してから借ります**。どちらも `context.Lifetime` に登録するので、使用が終わると、購読の解除、Map の返却の順に後始末されます。

```csharp
input.Find("Gameplay/Attack").OnPerformed().Subscribe(_ => Attack()).AddTo(context.Lifetime);
input.Borrow("Gameplay").AddTo(context.Lifetime);
```

## まだ決めていないこと

- **Map の優先順位**: いまは、有効な Map がすべて通知を受けます。Menu を開いて Enter を押すと、Submit と Attack の両方が動きます（テスト `EnterReachesBothMapsWhileMenuIsOpen` が現状を記録しています）。
- **UI の上のポインタ操作**: このサンプルには UI がありません。左クリックは UI の有無にかかわらず Attack になります。
