using R3;
using System;
using System.Collections.Generic;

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

    // 使用ごと・段階ごとに独立させる。購読が1件もなければリストも作らない。
    // 購読は Subject＋Where＋Take(1) を通さず、登録順の1本のリストを Publish から直接呼ぶ。
    // 利用者の処理から Publish までの呼び出しの段を減らすため（登録時の StackTrace が段数に比例して重くなる）。
    // 直接購読（Subscribe(Action)）と Observable 購読（AsObservable）を同じリストに入れるのは、
    // 混在したときの購読順、通知中の追加と取消、成功直後の OnCompleted、値なしの完了を、Subject を使っていた頃と同じに保つため。
    internal sealed class CompletionPhase : IDisposable
    {
        Func<bool> canContinue;
        Action<Exception> reportFailure;
        List<Entry> entries;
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
            Entry entry = new() { direct = onReady };
            (entries ??= new()).Add(entry);
            return entry;
        }

        internal Observable<Unit> Signal
        {
            get
            {
                if (closed) return Observable.Empty<Unit>();
                return signal ??= new PhaseObservable(this);
            }
        }

        internal void Fail(Exception exception)
        {
            if (!closed) reportFailure(exception ?? throw new ArgumentNullException(nameof(exception)));
        }

        internal void Publish()
        {
            if (closed) return;
            try
            {
                if (entries != null && canContinue())
                {
                    // 通知中に増えた購読は、現在の値を受け取らない（Dispose で値なしの完了になる）。
                    int count = entries.Count;
                    for (int i = 0; i < count; i++)
                    {
                        Entry entry = entries[i];
                        if (entry.canceled || entry.notified) continue;
                        // 先の購読が End・失敗を通知したら、後続へ値を送らない（現行の Where と同じ判定）。
                        if (closed || !canContinue()) continue;
                        entry.notified = true;
                        if (entry.direct != null)
                        {
                            try { entry.direct(); }
                            catch (Exception exception) { Fail(exception); }
                        }
                        else
                        {
                            entry.observer.OnNext(Unit.Default);
                            entry.observer.OnCompleted();
                        }
                    }
                }
            }
            finally { Dispose(); }
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            // 中止されて値に届かなかった Observable 購読も、値を通知せずに閉じる。
            var pending = entries;
            signal = null;
            entries = null;
            canContinue = null;
            reportFailure = null;
            if (pending == null) return;
            for (int i = 0; i < pending.Count; i++)
            {
                Entry entry = pending[i];
                if (entry.observer != null && !entry.canceled && !entry.notified) entry.observer.OnCompleted();
            }
        }

        sealed class Entry : IDisposable
        {
            internal Action direct;
            internal Observer<Unit> observer;
            internal bool canceled, notified;
            public void Dispose() => canceled = true;
        }

        sealed class PhaseObservable : Observable<Unit>
        {
            readonly CompletionPhase phase;
            internal PhaseObservable(CompletionPhase phase) => this.phase = phase;

            protected override IDisposable SubscribeCore(Observer<Unit> observer)
            {
                if (phase.closed)
                {
                    observer.OnCompleted();
                    return Disposable.Empty;
                }
                Entry entry = new() { observer = observer };
                (phase.entries ??= new()).Add(entry);
                return entry;
            }
        }
    }
}
