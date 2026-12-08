using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Prefabs;
using DIecast.Scopes;
using R3;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Samples.InputSample
{
    /// <summary>
    /// 入力 Mold のスコープ型。Mold の MoldMetadata で選ぶ。
    /// 引数の InputActionAsset は、シーンに置いた Mold の Inspector で入力する（Prefab の資産側では入力できない）。
    /// </summary>
    [MoldArgument(typeof(InputActionAsset))]
    public class InputSampleLifetime : LifetimeObject
    {
        protected override void Install(ContainerInstaller installer)
        {
            installer.Install<InputEventInstaller>();
        }

        protected override void Register(ComponentRegister register)
        {
            register.ComponentInChild<InputSampleBridge>();
            register.ComponentInChild<InputSampleConsumer>();
        }
    }

    /// <summary>
    /// Gameplay Map を借りて、Action をイベントへ橋渡しする。使用期間の終わりに、購読の解除 → 貸出の返却の順で後始末される。
    /// </summary>
    public class InputSampleBridge : MonoBehaviour, ISubscriberComponent
    {
        const string GameplayMap = "Gameplay";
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
            // 購読を先に登録し、貸出を最後に登録する。UsageLifetime は登録順に解除する。
            InputActionBridge.Publish(leases.Find("Gameplay/Confirm"), confirmEvents,
                (phase, _) => new ConfirmInputEvent(phase), () => leases.IsSettled(GameplayMap)).AddTo(context.Lifetime);
            InputActionBridge.Publish(leases.Find("Gameplay/Move"), moveEvents,
                (phase, input) => new MoveInputEvent(phase, input.ReadValue<Vector2>()), () => leases.IsSettled(GameplayMap)).AddTo(context.Lifetime);
            leases.Acquire(GameplayMap).AddTo(context.Lifetime);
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
