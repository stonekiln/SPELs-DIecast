using DIecast.Scopes;
using System;
using System.Collections.Generic;
using System.Linq;
using DIecast.Scopes.Messages;

namespace DIecast.Lifetimes.Lifecycle
{
    /// <summary>分類はEditorで保存し、使用期間を繰り返しても再分類しない。</summary>
    [Obsolete("Spawn Molds with a Factory, or drive components with DIecast.Testing.ComponentTestHost in tests. LifecycleParticipants becomes internal in 2.0.0.")]
    public sealed class LifecycleParticipants
    {
        internal readonly IInjectable[] Injectables;
        internal readonly IViewUpdatable[] Views;
        internal readonly IUsageSubscriber[] Subscribers;
        internal readonly IReleasable[] Releasables;
        public LifecycleParticipants(IInjectable[] injectables,
            IViewUpdatable[] views, IUsageSubscriber[] subscribers, IReleasable[] releasables)
        {
            Injectables = injectables;
            Views = views;
            Subscribers = subscribers;
            Releasables = releasables;
        }
        public static LifecycleParticipants From(IEnumerable<object> participants)
        {
            object[] targets = participants?.ToArray() ?? throw new ArgumentNullException(nameof(participants));
            return new(targets.OfType<IInjectable>().ToArray(),
                CreateViews(targets), targets.OfType<IUsageSubscriber>().ToArray(),
                targets.OfType<IReleasable>().ToArray());
        }

        internal static IViewUpdatable[] CreateViews(IEnumerable<object> participants)
        {
            List<IViewUpdatable> views = new();
            foreach (object participant in participants)
            {
                if (participant is IViewBindable bindable)
                {
                    if (participant is IViewUpdatable)
                        throw new InvalidOperationException(SpelsMessage.Format(27, participant.GetType().Name + " cannot implement both IViewBindable and IViewUpdatable."));
                    views.Add(new BoundView(bindable));
                }
                else if (participant is IViewUpdatable updatable)
                {
                    views.Add(updatable);
                }
            }
            return views.ToArray();
        }

        sealed class BoundView : IViewUpdatable
        {
            readonly IViewBindable component;
            ViewBinding binding;

            internal BoundView(IViewBindable component) => this.component = component;

            public void UpdateView(ViewContext context)
            {
                if (component is UnityEngine.Object unityObject && !unityObject) return;
                // 同じ個体の再使用時にも、最初に取得したデリゲートを使う。
                binding ??= component.View ?? throw new InvalidOperationException(SpelsMessage.Format(28, component.GetType().Name + ".View is null."));
                binding.ApplyFromSource();
                if (binding.Updated != null) context.UpdatedView.Subscribe(binding.Updated);
            }
        }
    }
}
