using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Scopes;
using R3;
using UnityEngine;

namespace DIecast.Samples.InputSample
{
    /// <summary>
    /// 入力イベントを受け取る側。EventPort を購読するだけで、Input System の型は知らない。
    /// 実際のゲームでは、この Mold の子スコープ（Stage など）に置き、同じイベントを注入して使う。
    /// </summary>
    public class InputSampleConsumer : MonoBehaviour, ISubscriberComponent
    {
        EventPort<ConfirmInputEvent> confirmEvents;
        EventPort<MoveInputEvent> moveEvents;

        public void Injection(InjectableResolver resolver)
        {
            resolver.Inject(out confirmEvents);
            resolver.Inject(out moveEvents);
        }

        public void Subscribe(SubscriptionContext context)
        {
            confirmEvents.Subscribe(input => Debug.Log("Confirm " + input.Phase)).AddTo(context.Lifetime);
            moveEvents.Subscribe(input => Debug.Log("Move " + input.Phase + " " + input.Value)).AddTo(context.Lifetime);
        }
    }
}
