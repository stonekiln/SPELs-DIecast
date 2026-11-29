using DIecast.Lifetimes.Lifecycle.Phases;
using System;

namespace DIecast.Lifetimes
{
    public sealed class ViewContext
    {
        readonly CompletionPhase phase;
        internal ViewContext(CompletionPhase phase) => this.phase = phase;
        public LifecycleCompletion UpdatedView => phase.Completion;
        public void Fail(Exception exception) => phase.Fail(exception);
    }

    public sealed class SubscriptionContext
    {
        readonly CompletionPhase phase;
        public UsageLifetime Lifetime { get; }
        internal SubscriptionContext(UsageLifetime lifetime, CompletionPhase phase)
        {
            Lifetime = lifetime;
            this.phase = phase;
        }
        public LifecycleCompletion Subscribed => phase.Completion;
        public void Fail(Exception exception) => phase.Fail(exception);
    }
}
