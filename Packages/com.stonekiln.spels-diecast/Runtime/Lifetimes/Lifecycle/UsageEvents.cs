#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using R3;

namespace DIecast.Lifetimes.Lifecycle
{
    /// <summary>
    /// 一回の使用に属する LifecycleEventHub。注入を求められたときに初めて作る（Hub を使わない Mold が、使用のたびに作らないように）。
    /// 使用が終わると要求を受け付けなくなるので、古い Hub を持ち続けても、次の使用を終わらせることはない。
    /// </summary>
    internal sealed class UsageEvents
    {
        readonly LifecycleRunner runner;
        readonly UsageLifetime usage;
        LifecycleEventHub hub;
        bool closed;

        internal UsageEvents(LifecycleRunner runner, UsageLifetime usage)
        {
            this.runner = runner;
            this.usage = usage;
        }

        /// <summary>用意済みの Hub をそのまま渡す。使用を持たないプレビューが使う。</summary>
        internal UsageEvents(LifecycleEventHub hub) => this.hub = hub;

        internal LifecycleEventHub Hub => hub ??= Create();

        LifecycleEventHub Create()
        {
            LifecycleEventHub created = new(new(), new(), new());
            if (closed)
            {
                // 返却時の再注入で初めて求められた場合。終わった使用のものなので、最初から完了した状態で渡す。
                created.End.OnCompleted();
                created.Destroy.OnCompleted();
                created.Spawn.OnCompleted();
                return created;
            }
            created.End.Subscribe(this, static (_, events) => events.runner.EndFrom(events.usage, false)).AddTo(usage);
            created.Destroy.Subscribe(this, static (_, events) => events.runner.EndFrom(events.usage, true)).AddTo(usage);
            created.Spawn.Subscribe(this, static (request, events) => events.runner.SpawnFrom(events.usage, request)).AddTo(usage);
            return created;
        }

        /// <summary>使用の終わりに呼ぶ。作っていれば、完了させる対象として返す（作っていなければ null）。</summary>
        internal LifecycleEventHub Close()
        {
            closed = true;
            return hub;
        }
    }
}
