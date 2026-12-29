using DIecast.Lifetimes.Lifecycle.Phases;
using DIecast.Lifetimes.Profiling;
using DIecast.Scopes;
using R3;
using System;
using System.Collections.Generic;
using DIecast.Scopes.Messages;

namespace DIecast.Lifetimes.Lifecycle
{
    public enum LifecycleState { Created, Starting, Active, Releasing, Released, Destroying, Disposed }

    /// <summary>対象一覧と固定コンテナを維持し、使用期間ごとに開始・終了する。</summary>
    [Obsolete("Spawn Molds with a Factory, or drive components with DIecast.Testing.ComponentTestHost in tests. LifecycleRunner becomes internal in 2.0.0.")]
    public sealed class LifecycleRunner : IDisposable
    {
        readonly LifecycleParticipants participants;
        readonly Action show;
        readonly Action hide;
        readonly Action destroy;
        readonly Action beforeRelease;
        readonly Action returnToPool;
        readonly Action clearArguments;
        readonly UsageLifetime management = new();
        UsageLifetime usage;
        UsageEvents usageEvents;
        InjectableResolver activeResolver;
        bool running;
        bool subscriptionsReady;
        Action<Exception> failStartingSpawn;
        // 開始中の失敗。Run のたびにクロージャを作らないよう、フィールドと使い回すデリゲートで持つ。
        Exception startFailure;
        readonly Func<bool> canContinue;
        readonly Action<Exception> failStart;
        bool endRequested;
        bool destroyRequested;
        bool disposeRequested;
        bool began;
        bool injected;

        /// <summary>注入の途中の部品。注入中に失敗したら、その部品を指したまま残るので、失敗した場所を知らせるのに使う。</summary>
        internal IInjectable Injecting { get; private set; }

        public LifecycleState State { get; private set; }

        public LifecycleRunner(IEnumerable<object> participants, LifecycleEventHub events,
            Action show, Action hide, Action destroy, Action beforeRelease = null,
            Action returnToPool = null, Action clearArguments = null)
            : this(LifecycleParticipants.From(participants), events, show, hide, destroy, beforeRelease, returnToPool, clearArguments) { }

        public LifecycleRunner(LifecycleParticipants participants, LifecycleEventHub events,
            Action show, Action hide, Action destroy, Action beforeRelease = null,
            Action returnToPool = null, Action clearArguments = null)
        {
            this.participants = participants ?? throw new ArgumentNullException(nameof(participants));
            this.show = show;
            this.hide = hide;
            this.destroy = destroy ?? throw new ArgumentNullException(nameof(destroy));
            this.beforeRelease = beforeRelease;
            this.returnToPool = returnToPool;
            this.clearArguments = clearArguments;
            canContinue = CanContinue;
            failStart = FailStart;
            if (events == null) throw new ArgumentNullException(nameof(events));
            // Containerから直接取得するHubは物理個体の管理用。通常のInjectionには期間専用Hubを渡す。
            events.End.Subscribe(_ => RequestEnd(false)).AddTo(management);
            events.Destroy.Subscribe(_ => RequestEnd(true)).AddTo(management);
            events.Spawn.Subscribe(Spawn).AddTo(management);
        }

        public void Run(InjectableResolver resolver)
        {
            if (State != LifecycleState.Created && !(State == LifecycleState.Released && returnToPool != null))
                throw new InvalidOperationException(SpelsMessage.Format(26, "This instance is not in a state where it can be started."));
            if (resolver == null) throw new ArgumentNullException(nameof(resolver));
            usage = new UsageLifetime();
            usageEvents = new UsageEvents(this, usage);
            endRequested = destroyRequested = disposeRequested = injected = subscriptionsReady = false;
            began = running = true;
            State = LifecycleState.Starting;
            startFailure = null;
            LifetimeStatistics.RecordStarted();
            try
            {
                failStartingSpawn = failStart;
                using var injection = new CompletionPhase(canContinue, failStart);
                activeResolver = resolver.WithLifecycleEvents(usageEvents, injection);
                using (LifetimeMarkers.Injection.Auto())
                {
                    IInjectable[] injectables = participants.Injectables;
                    for (int index = 0; index < injectables.Length; index++)
                    {
                        if (endRequested) break;
                        Injecting = injectables[index];
                        Injecting.Injection(activeResolver);
                    }
                    Injecting = null;
                    injected = !endRequested;
                    injection.Publish();
                }

                if (!endRequested && participants.Views.Length != 0)
                {
                    using var marker = LifetimeMarkers.UpdateView.Auto();
                    using var view = new CompletionPhase(canContinue, failStart);
                    var context = new ViewContext(view);
                    IViewUpdatable[] views = participants.Views;
                    for (int index = 0; index < views.Length; index++)
                    {
                        if (endRequested) break;
                        views[index].UpdateView(context);
                    }
                    view.Publish();
                }
                if (!endRequested && participants.Subscribers.Length != 0)
                {
                    using var marker = LifetimeMarkers.Subscribe.Auto();
                    using var subscribed = new CompletionPhase(canContinue, failStart);
                    var context = new SubscriptionContext(usage, subscribed);
                    IUsageSubscriber[] subscribers = participants.Subscribers;
                    for (int index = 0; index < subscribers.Length; index++)
                    {
                        if (endRequested) break;
                        subscribers[index].Subscribe(context);
                    }
                    subscriptionsReady = !endRequested;
                    subscribed.Publish();
                }
                if (!endRequested)
                {
                    subscriptionsReady = true;
                    using (LifetimeMarkers.Show.Auto()) show?.Invoke();
                    if (!endRequested) State = LifecycleState.Active;
                }
            }
            catch (Exception exception) { FailStart(exception); }
            finally { failStartingSpawn = null; running = false; }
            if (endRequested)
            {
                try { FinishEnd(); }
                catch (Exception exception) { startFailure = Combine(startFailure, exception); }
            }
            Exception failure = startFailure;
            startFailure = null;
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }

        // 期間専用の Hub から届く要求。使用が替わった後の古い Hub からの要求は無視する。
        internal void EndFrom(UsageLifetime source, bool permanently)
        {
            if (IsCurrent(source)) RequestEnd(permanently);
        }

        internal void SpawnFrom(UsageLifetime source, SpawnRequest request)
        {
            if (IsCurrent(source)) Spawn(request);
        }

        bool IsCurrent(UsageLifetime source) => ReferenceEquals(usage, source) && !source.IsDisposed;

        void Spawn(SpawnRequest request)
        {
            if (endRequested || !(State == LifecycleState.Active || (State == LifecycleState.Starting && subscriptionsReady))) return;
            try
            {
                if (request.Factory == null) throw new ArgumentNullException(nameof(request.Factory));
                request.Factory();
            }
            catch (Exception exception) when (State == LifecycleState.Starting && failStartingSpawn != null)
            {
                // EventPortを経由したFactoryの例外はR3の内側にあるため、開始処理へ明示的に戻す。
                failStartingSpawn(exception);
            }
        }

        bool CanContinue() => !endRequested;

        void FailStart(Exception exception)
        {
            startFailure = Combine(startFailure, exception);
            endRequested = destroyRequested = true;
        }

        internal void EndForOwner() => RequestEnd(false);

        void RequestEnd(bool permanently)
        {
            if (State == LifecycleState.Destroying || State == LifecycleState.Disposed) return;
            if (State == LifecycleState.Released && !permanently) return;
            // 先に作っただけの（まだ使っていない）プールの個体は、使用の終了では何もしない。待機のまま残す。
            if (State == LifecycleState.Created && returnToPool != null && !permanently) return;
            endRequested = true;
            destroyRequested |= permanently;
            if (!running && State != LifecycleState.Releasing) FinishEnd();
        }

        void FinishEnd()
        {
            using (LifetimeMarkers.End.Auto()) FinishEndCore();
        }

        void FinishEndCore()
        {
            if (State == LifecycleState.Destroying || State == LifecycleState.Disposed) return;
            if (began && !injected) destroyRequested = true;
            Exception failure = null;
            try { EndUse(); }
            catch (Exception exception) { failure = exception; destroyRequested = true; }
            try
            {
                if (destroyRequested || returnToPool == null)
                {
                    State = LifecycleState.Destroying;
                    destroy();
                }
                else returnToPool();
            }
            catch (Exception exception)
            {
                failure = Combine(failure, exception);
                if (State != LifecycleState.Destroying && State != LifecycleState.Disposed)
                {
                    State = LifecycleState.Destroying;
                    try { destroy(); }
                    catch (Exception cleanup) { failure = Combine(failure, cleanup); }
                }
            }
            if (disposeRequested)
            {
                try { CompleteDispose(); }
                catch (Exception exception) { failure = Combine(failure, exception); }
            }
            if (failure != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        }

        void EndUse()
        {
            if (!began) return;
            State = LifecycleState.Releasing;
            LifetimeStatistics.RecordEnded();
            // 失敗は稀なので、一覧は最初の失敗のときに作る。各処理は順番を変えず、失敗しても残りを続ける。
            List<Exception> failures = null;
            Attempt(beforeRelease, ref failures);
            try { usage.Dispose(); }
            catch (Exception exception) { AddFailure(ref failures, exception); }
            IReleasable[] releasables = participants.Releasables;
            for (int index = releasables.Length - 1; index >= 0; index--)
            {
                try { releasables[index].Release(); }
                catch (Exception exception) { AddFailure(ref failures, exception); }
            }
            Attempt(hide, ref failures);
            LifecycleEventHub events = usageEvents.Close();
            if (events != null)
            {
                // 完了したHubはDisposeせず完了状態に保つ。遅延した古いOnNextを安全に無視する。
                try { events.End.OnCompleted(); }
                catch (Exception exception) { AddFailure(ref failures, exception); }
                try { events.Destroy.OnCompleted(); }
                catch (Exception exception) { AddFailure(ref failures, exception); }
                try { events.Spawn.OnCompleted(); }
                catch (Exception exception) { AddFailure(ref failures, exception); }
            }
            Attempt(clearArguments, ref failures);
            if (returnToPool != null && injected)
            {
                IInjectable[] injectables = participants.Injectables;
                for (int index = 0; index < injectables.Length; index++)
                {
                    try { injectables[index].Injection(activeResolver); }
                    catch (Exception exception) { AddFailure(ref failures, exception); }
                }
            }
            began = injected = subscriptionsReady = false;
            activeResolver = null;
            usageEvents = null;
            usage = null;
            State = LifecycleState.Released;
            if (failures != null) throw new AggregateException(failures);
        }

        public void Dispose()
        {
            if (State == LifecycleState.Disposed) return;
            endRequested = destroyRequested = disposeRequested = true;
            if (running) return;
            try { EndUse(); }
            finally { CompleteDispose(); }
        }

        void CompleteDispose()
        {
            try { management.Dispose(); }
            finally { State = LifecycleState.Disposed; }
        }

        static void Attempt(Action action, ref List<Exception> failures)
        {
            try { action?.Invoke(); }
            catch (Exception exception) { AddFailure(ref failures, exception); }
        }
        static void AddFailure(ref List<Exception> failures, Exception exception) => (failures ??= new()).Add(exception);
        static Exception Combine(Exception first, Exception second)
            => first == null ? second : new AggregateException(first, second);
    }
}
