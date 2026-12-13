using DIecast.Lifetimes;
using DIecast.Scopes;
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer;
using VContainer.Unity;

namespace DIecast.Events
{
    /// <summary>
    /// Inspector に書いた Map を、使用期間のあいだ借りる部品。生成した橋渡しを使わず、貸出だけを宣言したいときに使う。
    /// 貸出は、同じ使用の全部品の購読が終わったあとに行う（返すときは、購読の解除が先になる）。
    /// </summary>
    public sealed class InputMapRequester : MonoBehaviour, ISubscriberComponent
    {
#if UNITY_EDITOR
        [Tooltip("A reference used only to pick Maps. The asset that is leased at run time is decided by DI.")]
        [SerializeField] InputActionAsset actionReference;
#endif
        [SerializeField] string[] maps = Array.Empty<string>();
        [Tooltip("When true, the Maps are leased exclusively. All other Maps are paused until they are returned.")]
        [SerializeField] bool exclusive;
        InputMapLeases leases;

        public void Injection(InjectableResolver resolver) => resolver.Inject(out leases);

        public void Subscribe(SubscriptionContext context)
        {
            context.Subscribed.Subscribe(() =>
            {
                foreach (string mapName in maps)
                {
                    IDisposable lease = exclusive ? leases.AcquireExclusive(mapName) : leases.Acquire(mapName);
                    lease.AddTo(context.Lifetime);
                }
            });
        }
    }
}
