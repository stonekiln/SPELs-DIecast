# Shooting サンプル

弾を撃つ1つの題材で、次の4つを使う例です。

| 使うもの | 場所 |
|---|---|
| プール（`PooledFactory`） | `Cannon` が弾を再利用する。弾は目標に届くと、自分で使用を終えてプールへ戻る |
| 親子のスコープ | 弾は砲台の子のスコープになり、砲台が登録した `TickEvent`・`HitEvent` を受け取る |
| 外から進める時間 | 弾は `Update` を持たず、`Cannon.Step(deltaTime)` が発行する `TickEvent` で動く |
| 別の場所へ移すポップアップ | `Cannon` が結果の表示をシーンの場所へ移し、`IOwnershipTracker` に表示と破棄を預ける |

## 手順

1. Package Manager の SPELs-DIecast で、Samples の Shooting を Import する。
2. メニューの `Tools > SPELs-DIecast Shooting sample > Create Molds` を実行する。`Samples/Bullet` と `Samples/Cannon` の Mold ができる。
3. シーンに空の GameObject を作り、`ShootingStarter` を付ける。ポップアップを別の場所に出したいときは、`Popup Layer` に Canvas などを指定する。
4. シーンを保存して再生する。5 発当たると `Clear!` が出る。

Play 中の `SPELs-DIecast > Mold catalog` の Runtime タブで、砲台と弾のスコープ、プールの状態を見られます。
