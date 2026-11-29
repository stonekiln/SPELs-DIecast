using R3;
using System;

namespace DIecast.Lifetimes.Lifecycle.Phases
{
    /// <summary>使用開始の段階が正常に完了したときに、一度だけ通知する。</summary>
    public sealed class LifecycleCompletion
    {
        internal static readonly LifecycleCompletion Empty = new(null);
        readonly CompletionPhase phase;

        internal LifecycleCompletion(CompletionPhase phase) => this.phase = phase;

        /// <summary>同期処理を登録する。処理中の例外はライフサイクルの開始処理へ戻る。</summary>
        public IDisposable Subscribe(Action onReady)
        {
            if (onReady == null) throw new ArgumentNullException(nameof(onReady));
            return phase?.Subscribe(onReady) ?? Disposable.Empty;
        }

        /// <summary>R3の演算子や終了通知を使うための、読み取り専用の通知を返す。</summary>
        public Observable<Unit> AsObservable() => phase?.Signal ?? Observable.Empty<Unit>();
    }

    // 使用ごと・段階ごとに独立させる。購読する対象がなければSubjectは不要。
    internal sealed class CompletionPhase : IDisposable
    {
        Func<bool> canContinue;
        Action<Exception> reportFailure;
        Subject<Unit> source;
        Observable<Unit> signal;
        LifecycleCompletion completion;
        bool closed;

        internal CompletionPhase(Func<bool> canContinue, Action<Exception> reportFailure)
        {
            this.canContinue = canContinue;
            this.reportFailure = reportFailure;
        }

        internal LifecycleCompletion Completion => completion ??= new(this);

        internal IDisposable Subscribe(Action onReady)
        {
            if (closed) return Disposable.Empty;
            // R3はコールバックの例外をOnErrorResumeへ流すため、同じ開始処理の失敗として扱う。
            return Signal.Subscribe(_ => onReady(), Fail, result =>
            {
                if (result.IsFailure) Fail(result.Exception);
            });
        }

        internal Observable<Unit> Signal
        {
            get
            {
                if (closed) return Observable.Empty<Unit>();
                if (signal == null)
                {
                    source = new Subject<Unit>();
                    // 先の購読がReleaseまたは失敗を通知したら、後続へOnNextを送らない。
                    signal = source.Where(_ => !closed && canContinue()).Take(1);
                }
                return signal;
            }
        }

        internal void Fail(Exception exception)
        {
            if (!closed) reportFailure(exception ?? throw new ArgumentNullException(nameof(exception)));
        }

        internal void Publish()
        {
            if (closed) return;
            try { if (source != null && canContinue()) source.OnNext(Unit.Default); }
            finally { Dispose(); }
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            // 中止されてTake(1)に届かなかった購読も、値を通知せずに閉じる。
            var pending = source;
            signal = null;
            source = null;
            canContinue = null;
            reportFailure = null;
            pending?.OnCompleted();
        }
    }
}
