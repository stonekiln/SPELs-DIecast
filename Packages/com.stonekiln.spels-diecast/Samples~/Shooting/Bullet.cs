using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Scopes;
using R3;
using UnityEngine;

namespace DIecast.Samples.Shooting
{
    /// <summary>上へ飛び、目標の高さに届いたら使用を終える。プールで生成したので、終えるとプールへ戻る。</summary>
    public class Bullet : MonoBehaviour, ISubscriberComponent
    {
        [SerializeField] float speed = 8f;
        [SerializeField] float height = 4f;

        EventPort<TickEvent> ticks;
        EventPort<HitEvent> hits;
        LifecycleEventHub lifecycle;

        public void Injection(InjectableResolver resolver)
        {
            // TickEvent と HitEvent は、親（砲台）のスコープに登録されたものを受け取る。
            resolver.Inject(out ticks);
            resolver.Inject(out hits);
            resolver.Inject(out lifecycle);
        }

        public void Subscribe(SubscriptionContext context)
        {
            // 再利用した個体は、前の位置に残っている。使用のたびに戻す。
            transform.localPosition = Vector3.zero;
            ticks.Subscribe(Move).AddTo(context.Lifetime);
        }

        void Move(TickEvent tick)
        {
            transform.localPosition += Vector3.up * (speed * tick.DeltaTime);
            if (transform.localPosition.y < height) return;
            hits.OnNext(new HitEvent());
            lifecycle.End.OnNext(new EndRequest());
        }
    }
}
