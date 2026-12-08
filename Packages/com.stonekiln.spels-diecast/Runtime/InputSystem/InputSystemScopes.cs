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
    /// 入力用の Mold に付ける部品。Action 資産と Map の優先順位を Inspector で設定し、<see cref="InputMapLeases"/> を持つ。
    /// 設定を Mold の部品に置くので、シーンに置いた Mold でも、Factory で生成する Mold でも同じように使える。
    /// </summary>
    public sealed class InputSystemHost : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;
        [SerializeField] InputMapPriority priority;
        InputMapLeases leases;

        public InputMapLeases Leases => leases ??= Create();

        InputMapLeases Create()
        {
            if (!actions) throw new InvalidOperationException(name + ": InputSystemHost に Action 資産が設定されていません。");
            return new InputMapLeases(actions, priority);
        }

        void OnDestroy() => leases?.Dispose();
    }

    /// <summary>貸出を DI に登録する。スコープの Install から呼ぶ（<c>installer.Install&lt;InputSystemInstaller&gt;()</c>）。</summary>
    public class InputSystemInstaller : IInstaller
    {
        public void Install(IContainerBuilder builder)
        {
            builder.Register(resolver => resolver.Resolve<InputSystemHost>().Leases, VContainer.Lifetime.Singleton);
        }
    }

    /// <summary>
    /// すぐ使える入力用のスコープ型。Mold の Inspector でスコープ型に選び、Mold の子に <see cref="InputSystemHost"/> を付ける。
    /// 子スコープ（Stage など）をこの Mold の子に置くと、貸出を注入して使える。
    /// 別の部品も登録したいときは、この型を継承するか、同じ Install と Register を自分のスコープ型に書く。
    /// </summary>
    public class InputSystemLifetime : LifetimeObject
    {
        // 派生型（生成されるスコープ型など）が、イベントの登録や部品の登録を足せるよう、base を呼べる形にしておく。
        protected override void Install(ContainerInstaller installer)
        {
            installer.Install<InputSystemInstaller>();
        }

        protected override void Register(ComponentRegister register)
        {
            register.ComponentInChild<InputSystemHost>();
        }
    }

    /// <summary>
    /// Inspector に書いた Map を、使用期間のあいだ借りる部品。生成した橋渡しを使わず、貸出だけを宣言したいときに使う。
    /// 貸出は、同じ使用の全部品の購読が終わったあとに行う（返すときは、購読の解除が先になる）。
    /// </summary>
    public sealed class InputMapRequester : MonoBehaviour, ISubscriberComponent
    {
        [SerializeField] string[] maps = Array.Empty<string>();
        [Tooltip("true にすると、排他で借りる。それ以外の Map は返されるまで一時停止する。")]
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
