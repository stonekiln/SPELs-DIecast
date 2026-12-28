using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Prefabs;
using DIecast.Scopes;
using R3;
using System;
using UnityEngine;

namespace DIecast.Samples.Shooting
{
    /// <summary>
    /// 砲台。一定の間隔で弾を撃ち、当たった数が <see cref="hitsForPopup"/> になったら結果を出す。
    /// 時間は <see cref="Step"/> で外から進めるので、テストは Play の実時間を待たずに確かめられる。
    /// </summary>
    public class Cannon : MonoBehaviour, ILifetimeSpawner, ISubscriberComponent
    {
        [Mold("Samples/Bullet")]
        PooledFactory<Action> bullets;

        /// <summary>結果のポップアップ（Mold の子）。最初は非表示にしておく。</summary>
        [SerializeField] GameObject popup;
        [SerializeField] float interval = 0.3f;
        [SerializeField] int hitsForPopup = 5;

        EventPort<TickEvent> ticks;
        EventPort<HitEvent> hits;
        IOwnershipTracker ownership;
        PopupLayer layer;
        float wait;
        int hitCount;

        /// <summary>貸し出し中の弾の数。</summary>
        public int FlyingBullets => bullets.ActiveCount;
        public int HitCount => hitCount;

        public void SpawnConfigure(SpawnerBuilder builder)
        {
            builder.Register().Inject(out bullets, maxRetained: 16);
        }

        public void Injection(InjectableResolver resolver)
        {
            resolver.Inject(out ticks);
            resolver.Inject(out hits);
            resolver.Inject(out ownership);
            resolver.Inject(out layer);
        }

        public void Subscribe(SubscriptionContext context)
        {
            wait = 0;
            hitCount = 0;
            // ポップアップは別の Canvas などへ移すので、表示と破棄をこのスコープに預ける。使用が終わると非表示に戻る。
            popup.transform.SetParent(layer.Root, false);
            ownership.Track(popup, OwnedLifetime.Scope, OwnedVisibility.Restore);
            hits.Subscribe(_ =>
            {
                hitCount++;
                if (hitCount == hitsForPopup) popup.SetActive(true);
            }).AddTo(context.Lifetime);
        }

        /// <summary>時間を進める。間隔ごとに1発撃ち、飛んでいる弾を動かす。</summary>
        public void Step(float deltaTime)
        {
            wait -= deltaTime;
            if (wait <= 0)
            {
                wait += interval;
                bullets.Spawn();
            }
            ticks.OnNext(new TickEvent(deltaTime));
        }

        void Update() => Step(Time.deltaTime);
    }
}
