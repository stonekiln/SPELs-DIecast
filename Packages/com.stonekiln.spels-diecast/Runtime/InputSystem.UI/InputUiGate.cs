using DIecast.Lifetimes;
using DIecast.Scopes;
using UnityEngine;

namespace DIecast.Events
{
    /// <summary>
    /// 付けたスコープの使用期間のあいだ、UI の上で始まったポインター操作を Map の Action へ通さない。
    /// 貸出を持つスコープ（InputSystemLifetime など）の子に付ける。
    /// </summary>
    public sealed class InputUiGate : MonoBehaviour, ISubscriberComponent
    {
        [Tooltip("true: クリックやドラッグを受ける UI だけを対象にする。false: Raycast の的になる UI を何でも対象にする。")]
        [SerializeField] bool onlyInteractive = true;
        InputMapLeases leases;

        public void Injection(InjectableResolver resolver) => resolver.Inject(out leases);

        public void Subscribe(SubscriptionContext context)
        {
            leases.AddFilter(new UiPressFilter(onlyInteractive)).AddTo(context.Lifetime);
        }
    }
}
