using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Scopes;
using R3;
using UnityEngine;

namespace DIecast.Samples.Basic
{
    /// <summary>生成時の引数。Factory の Spawn に渡した値が、スコープ内の Component へ注入される。</summary>
    /// <param name="Name">あいさつする相手</param>
    public sealed record Greeting(string Name);

    /// <summary>スコープのイベントを購読して発行する。Hello Prefab の子オブジェクトに付ける。</summary>
    public class HelloGreeter : MonoBehaviour, ISubscriberComponent
    {
        EventPort<GreetEvent> greetEvents;
        Greeting greeting;

        public void Injection(InjectableResolver resolver)
        {
            resolver.Inject(out greetEvents);
            resolver.Inject(out greeting);
        }

        public void Subscribe(SubscriptionContext context)
        {
            // 使用ごとの購読は context.Lifetime に登録する。使用が終わると自動で解除される。
            greetEvents.Subscribe(greet => Debug.Log(greet.Message)).AddTo(context.Lifetime);
            greetEvents.OnNext(new GreetEvent("Hello, " + greeting.Name));
        }
    }
}
