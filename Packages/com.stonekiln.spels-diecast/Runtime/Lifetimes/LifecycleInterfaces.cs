using DIecast.Scopes;

namespace DIecast.Lifetimes
{
    /// <summary>今の状態を表示に写す部品。注入の後、購読の前に、使用のたびに呼ばれる。</summary>
    public interface IViewUpdatable { void UpdateView(ViewContext context); }
    /// <summary>使用のあいだ購読する部品。購読は <c>AddTo(context.Lifetime)</c> で使用期間に結び付ける。</summary>
    public interface IUsageSubscriber { void Subscribe(SubscriptionContext context); }
    /// <summary>使用の終わりに後始末をする部品。購読の解除の後、登録と逆の順で呼ばれる。</summary>
    public interface IReleasable { void Release(); }

    public interface ISubscriberComponent : IInjectable, IUsageSubscriber { }
    public interface IViewUpdater : IInjectable, IViewUpdatable { }
    public interface ISubscribingViewUpdater : IViewUpdater, ISubscriberComponent { }
}
