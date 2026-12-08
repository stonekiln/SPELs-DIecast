using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Scopes;
using R3;
using UnityEngine;

namespace DIecast.Samples.InputSample
{
    /// <summary>
    /// Action をイベントへ橋渡しする。どの Map を有効にするかは、同じ Mold に付けた InputMapRequester（Inspector で Gameplay を指定）が決める。
    /// 橋渡しの購読が先、貸出が後に登録されるので、使用が終わると購読の解除 → Disable の順で後始末される。
    /// </summary>
    public class InputSampleBridge : MonoBehaviour, ISubscriberComponent
    {
        InputMapLeases leases;
        EventPort<ConfirmInputEvent> confirmEvents;
        EventPort<MoveInputEvent> moveEvents;

        public void Injection(InjectableResolver resolver)
        {
            resolver.Inject(out leases);
            resolver.Inject(out confirmEvents);
            resolver.Inject(out moveEvents);
        }

        public void Subscribe(SubscriptionContext context)
        {
            InputActionBridge.Publish(leases, leases.Find("Gameplay/Confirm"), confirmEvents,
                (phase, _) => new ConfirmInputEvent(phase)).AddTo(context.Lifetime);
            InputActionBridge.Publish(leases, leases.Find("Gameplay/Move"), moveEvents,
                (phase, input) => new MoveInputEvent(phase, input.ReadValue<Vector2>())).AddTo(context.Lifetime);
        }
    }
}
