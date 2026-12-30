using R3;
using System;
using VContainer;

namespace DIecast.Events
{
    /// <summary>
    /// 全てのイベントメッセージはこれを継承すること
    /// </summary>
    public abstract record EventObject;
    public abstract record RequestEvent : EventObject;
    public abstract record ResponseEvent : EventObject;

    /// <summary>
    /// イベントを受け取るだけの窓口。<see cref="EventPort{T}"/> と同じものを、発行できない型で受け取る。
    /// <c>RegisterEvent</c> と <c>RegisterEventHub</c> で登録したイベントは、この型でも注入できる。
    /// </summary>
    /// <typeparam name="T">イベントメッセージ</typeparam>
    public interface IEventSource<T> where T : EventObject
    {
        /// <summary>購読に使う <see cref="Observable{T}"/> を返す。返る値からは発行できない。</summary>
        Observable<T> AsObservable();
    }

    /// <summary>
    /// イベントを発行するためのクラス
    /// </summary>
    /// <typeparam name="T">イベントメッセージ</typeparam>
    public class EventPort<T> : Subject<T>, IEventSource<T> where T : EventObject
    {
        // 明示的な実装にして、EventPort の型で使う側の Subscribe や演算子の解決を変えない。
        Observable<T> IEventSource<T>.AsObservable() => ((Observable<T>)this).AsObservable();
    }

    /// <summary>
    /// イベントから別のイベントへ処理を連結させるためのイベントオブジェクト
    /// </summary>
    public class EventExchangerObservable<TReq, TRes>
    {
        Observable<TReq> Request { get; init; }
        Subject<TRes> Response { get; init; }

        public EventExchangerObservable(Observable<TReq> req, Subject<TRes> res)
        {
            Request = req;
            Response = res;
        }
        /// <summary>
        /// 受信側のイベントを受信した際のコールバックを設定し、その結果を送信側のイベントで送信する
        /// </summary>
        /// <param name="func">コールバック</param>
        /// <returns>受信側のDisposable</returns>
        public IDisposable Subscribe(Func<TReq, TRes> func)
        {
            return Request.Subscribe(req => Response.OnNext(func(req)));
        }
    }

    [EventHub]
    public class EventExchanger<TReq, TRes>
        where TReq : RequestEvent
        where TRes : ResponseEvent
    {
        public EventPort<TReq> Request { get; private set; }
        public EventPort<TRes> Response { get; private set; }

        [Inject]
        void Construct(EventPort<TReq> request, EventPort<TRes> response)
        {
            Request = request;
            Response = response;
        }

        public EventExchangerObservable<TReq, TRes> AsObservable()
        {
            return new(Request, Response);
        }
    }
}