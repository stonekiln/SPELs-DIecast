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
using DIecast.Scopes.Messages;

namespace DIecast.Lifetimes.Lifecycle
{
    // プレビュー用に複製した部品だけをこの入口に渡す。
    internal static class ViewPreviewRunner
    {
        internal static void Run(MonoBehaviour component, IReadOnlyList<object> values)
        {
            using var dummy = new PreviewResolver(null);
            Prepare(component, dummy, binding =>
            {
                binding.ApplyPreview(values);
                return true;
            });
        }

        /// <summary>
        /// 置いた Mold に入力した引数だけで依存が解決できる部品を、実行時と同じ source で描く。
        /// 引数を1つも要求しない部品、引数以外の依存（イベント・他のサービスなど）を要求する部品は、
        /// 実際の値を作れないので何もせず false を返す。呼び出し側が表示入力で描く。
        /// </summary>
        internal static bool TryRunFromArguments(MonoBehaviour component, IReadOnlyDictionary<Type, object> arguments)
        {
            using var dummy = new PreviewResolver(arguments);
            try
            {
                return Prepare(component, dummy, binding =>
                {
                    if (dummy.ResolvedOtherDependency || !dummy.ResolvedArgument) return false;
                    binding.ApplyFromSource();
                    return true;
                });
            }
            catch when (dummy.ResolvedOtherDependency)
            {
                // 引数以外の依存がダミーの値（null）だったために失敗したので、失敗とは見なさず表示入力へ回す。
                return false;
            }
        }

        // 注入までを実行時と同じ順で行い、部品が受け取ったイベントの口は描画が終わるまで生かしておく。
        static bool Prepare(MonoBehaviour component, PreviewResolver dummy, Func<ViewBinding, bool> apply)
        {
            if (!component || component is not IViewBindable bindable)
                throw new ArgumentException(SpelsMessage.Format(29, "A component that implements IViewBindable is required."), nameof(component));

            using var release = new EventPort<EndRequest>();
            using var destroy = new EventPort<DestroyRequest>();
            using var spawn = new EventPort<SpawnRequest>();
            var events = new LifecycleEventHub(release, destroy, spawn);
            Exception failure = null;
            using var injected = new CompletionPhase(() => failure == null, exception => failure ??= exception);
            var resolver = new InjectableResolver(dummy).WithLifecycleEvents(new UsageEvents(events), injected);

            if (component is IInjectable injectable) injectable.Injection(resolver);
            injected.Publish();
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();

            var binding = bindable.View ?? throw new InvalidOperationException(SpelsMessage.Format(28, component.GetType().Name + ".View is null."));
            return apply(binding);
        }

        // 置いた Mold の引数の型だけ実際の値を返し、それ以外は既定値を返す。どちらを要求されたかは、
        // 呼び出し側が「引数だけで描けるか」を判断するために記録する。
        sealed class PreviewResolver : IObjectResolver
        {
            readonly IReadOnlyDictionary<Type, object> arguments;

            internal PreviewResolver(IReadOnlyDictionary<Type, object> arguments) => this.arguments = arguments;

            internal bool ResolvedArgument { get; private set; }
            internal bool ResolvedOtherDependency { get; private set; }

            public object ApplicationOrigin => null;
            public DiagnosticsCollector Diagnostics { get; set; }

            public object Resolve(Type type, object key = null)
            {
                if (arguments != null && arguments.TryGetValue(type, out object argument))
                {
                    ResolvedArgument = true;
                    return argument;
                }
                ResolvedOtherDependency = true;
                return type.IsValueType ? Activator.CreateInstance(type) : null;
            }

            public bool TryResolve(Type type, out object resolved, object key = null)
            {
                resolved = Resolve(type, key);
                return true;
            }

            public object Resolve(Registration registration) => Resolve(registration.ImplementationType);
            public IScopedObjectResolver CreateScope(Action<IContainerBuilder> installation = null)
                => throw new NotSupportedException(SpelsMessage.Format(30, "A child scope cannot be created in a preview."));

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
