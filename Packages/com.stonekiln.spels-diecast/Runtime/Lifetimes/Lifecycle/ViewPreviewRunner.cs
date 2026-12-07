#if UNITY_EDITOR
using DIecast.Events;
using DIecast.Lifetimes.Lifecycle.Phases;
using DIecast.Scopes;
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using UnityEngine;
using VContainer;
using VContainer.Diagnostics;

namespace DIecast.Lifetimes.Lifecycle
{
    // プレビュー用に複製した部品だけをこの入口に渡す。
    internal static class ViewPreviewRunner
    {
        internal static void Run(MonoBehaviour component, IReadOnlyList<object> values)
        {
            if (!component || component is not IViewBindable bindable)
                throw new ArgumentException("IViewBindable を実装した部品が必要です。", nameof(component));

            using var dummy = new PreviewResolver();
            using var release = new EventPort<ReleaseRequest>();
            using var destroy = new EventPort<DestroyRequest>();
            using var spawn = new EventPort<SpawnRequest>();
            var events = new LifecycleEventHub(release, destroy, spawn);
            Exception failure = null;
            using var injected = new CompletionPhase(() => failure == null, exception => failure ??= exception);
            var resolver = new InjectableResolver(dummy).WithLifecycleEvents(events, injected);

            if (component is IInjectable injectable) injectable.Injection(resolver);
            injected.Publish();
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();

            var binding = bindable.View ?? throw new InvalidOperationException(component.GetType().Name + ".View が null です。");
            binding.ApplyPreview(values);
        }

        sealed class PreviewResolver : IObjectResolver
        {
            public object ApplicationOrigin => null;
            public DiagnosticsCollector Diagnostics { get; set; }

            public object Resolve(Type type, object key = null)
                => type.IsValueType ? Activator.CreateInstance(type) : null;

            public bool TryResolve(Type type, out object resolved, object key = null)
            {
                resolved = Resolve(type, key);
                return true;
            }

            public object Resolve(Registration registration) => Resolve(registration.ImplementationType);
            public IScopedObjectResolver CreateScope(Action<IContainerBuilder> installation = null)
                => throw new NotSupportedException("プレビューでは子スコープを作成できません。");

            public void Inject(object instance) { }

            public bool TryGetRegistration(Type type, out Registration registration, object key = null)
            {
                registration = null;
                return false;
            }

            public void Dispose() { }
        }
    }
}
#endif
