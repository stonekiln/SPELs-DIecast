using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Scopes;
using UnityEngine;

namespace DIecast.Samples.InputSample
{
    /// <summary>
    /// 入力 Mold のスコープ型。Mold の MoldMetadata で選ぶ。
    /// InputSystemLifetime が、貸出（InputMapLeases）の登録と、Inspector に置いた InputSystemHost の登録を済ませている。
    /// </summary>
    public class InputSampleLifetime : InputSystemLifetime
    {
        protected override void Install(ContainerInstaller installer)
        {
            base.Install(installer);
            installer.Install<InputEventInstaller>();
        }

        protected override void Register(ComponentRegister register)
        {
            base.Register(register);
            register.ComponentInChild<InputSampleBridge>();
            register.ComponentInChild<InputSampleConsumer>();
        }
    }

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
