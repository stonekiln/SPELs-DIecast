using DIecast.Lifetimes;
using DIecast.Scopes;
using R3;
using UnityEngine;

namespace DIecast.Tests.InputSample
{
    /// <summary>使っている間だけ Menu Map を借りる。Escape で自分の使用を終える。</summary>
    public sealed class InputDemoMenu : MonoBehaviour, ISubscriberComponent
    {
        InputMapLender input;
        LifecycleEventHub lifecycle;

        public bool IsOpen { get; private set; }
        public int SubmitCount { get; private set; }

        public void Injection(InjectableResolver resolver)
        {
            resolver.Inject(out input);
            resolver.Inject(out lifecycle);
        }

        public void Subscribe(SubscriptionContext context)
        {
            input.Find("Menu/Submit").OnPerformed().Subscribe(_ =>
            {
                SubmitCount++;
                Debug.Log($"Input Demo: Submit ({SubmitCount})", this);
            }).AddTo(context.Lifetime);

            input.Find("Menu/Close").OnPerformed()
                .Subscribe(_ => lifecycle.Release.OnNext(new()))
                .AddTo(context.Lifetime);

            input.Borrow("Menu").AddTo(context.Lifetime);

            IsOpen = true;
            Debug.Log("Input Demo: Menu を開きました", this);
            Disposable.Create(() =>
            {
                IsOpen = false;
                Debug.Log("Input Demo: Menu を閉じました");
            }).AddTo(context.Lifetime);
        }
    }
}
