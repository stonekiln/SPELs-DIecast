using DIecast.Lifetimes;
using DIecast.Lifetimes.Lifecycle;
using DIecast.Lifetimes.Lifecycle.Phases;
using System;
using VContainer;

namespace DIecast.Scopes
{
    /// <summary>
    /// 依存関係をInject可能なクラスを実装する
    /// </summary>
    public interface IInjectable
    {
        /// <summary>
        /// ここでフィールドのインジェクトを行う
        /// </summary>
        /// <param name="resolver">使用するcontainer</param>
        void Injection(InjectableResolver resolver);
    }
    /// <summary>
    /// インジェクトを行うためのコンテナ
    /// </summary>
    public class InjectableResolver
    {
        IObjectResolver Resolver { get; init; }
        readonly UsageEvents usageEvents;
        readonly CompletionPhase injection;

        public LifecycleCompletion Injected => injection?.Completion ?? LifecycleCompletion.Empty;
        public void Fail(Exception exception) => injection?.Fail(exception);

        public InjectableResolver(IObjectResolver resolver)
        {
            Resolver = resolver;
        }

        InjectableResolver(IObjectResolver resolver, UsageEvents usageEvents, CompletionPhase injection)
        {
            Resolver = resolver;
            this.usageEvents = usageEvents;
            this.injection = injection;
        }

        internal InjectableResolver WithLifecycleEvents(UsageEvents events, CompletionPhase injection)
            => new(Resolver, events, injection);

        /// <summary>
        /// 引数にとった変数に依存関係を解決した状態のインスタンスを渡す
        /// </summary>
        /// <typeparam name="T">注入する型</typeparam>
        /// <param name="value">注入する変数</param>
        public void Inject<T>(out T value)
        {
            value = usageEvents != null && typeof(T) == typeof(LifecycleEventHub)
                ? (T)(object)usageEvents.Hub : Resolver.Resolve<T>();
        }
        /// <summary>
        /// 複数の変数へ、左から順に1つずつ <see cref="Inject{T}(out T)"/> を呼ぶのと同じ。途中で解決できなければ、残りは解決しない。
        /// </summary>
        public void Inject<T1, T2>(out T1 value1, out T2 value2)
        {
            Inject(out value1);
            Inject(out value2);
        }

        /// <inheritdoc cref="Inject{T1, T2}(out T1, out T2)"/>
        public void Inject<T1, T2, T3>(out T1 value1, out T2 value2, out T3 value3)
        {
            Inject(out value1);
            Inject(out value2);
            Inject(out value3);
        }

        /// <inheritdoc cref="Inject{T1, T2}(out T1, out T2)"/>
        public void Inject<T1, T2, T3, T4>(out T1 value1, out T2 value2, out T3 value3, out T4 value4)
        {
            Inject(out value1);
            Inject(out value2);
            Inject(out value3);
            Inject(out value4);
        }

        /// <summary>
        /// DI登録された種類のインスタンスを取得する
        /// </summary>
        /// <typeparam name="T">取得するインスタンスの種類</typeparam>
        /// <returns>依存解決済みのインスタンス</returns>
        public T GetComponent<T>()
        {
            Inject(out T value);
            return value;
        }
    }
}
