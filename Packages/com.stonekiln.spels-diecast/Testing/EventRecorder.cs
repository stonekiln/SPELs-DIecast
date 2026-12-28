using R3;
using System;
using System.Collections.Generic;

namespace DIecast.Testing
{
    /// <summary>
    /// <see cref="DIecast.Events.EventPort{T}"/> などの発行を、順番どおりに記録する。
    /// 個体のイベントは使用が終わると完了するので、記録はその使用の分だけになる。
    /// </summary>
    public sealed class EventRecorder<T> : IDisposable
    {
        readonly List<T> events = new();
        readonly IDisposable subscription;

        public EventRecorder(Observable<T> source)
            => subscription = (source ?? throw new ArgumentNullException(nameof(source))).Subscribe(events, static (value, list) => list.Add(value));

        /// <summary>記録した発行。</summary>
        public IReadOnlyList<T> Events => events;
        public void Clear() => events.Clear();
        public void Dispose() => subscription.Dispose();
    }
}
