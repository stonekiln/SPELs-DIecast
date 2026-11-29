using R3;

namespace DIecast.Events
{
    public static class EventBusExtensions
    {
        /// <summary>
        /// イベントを監視し別のイベントを発火するためのイベントオブジェクトを作成する
        /// </summary>
        /// <typeparam name="TReq">受信用イベントメッセージ</typeparam>
        /// <typeparam name="TRes">発振用イベントメッセージ</typeparam>
        /// <param name="current">受信用イベント</param>
        /// <param name="next">発振用イベント</param>
        /// <returns>作成されたイベントオブジェクト</returns>
        public static EventExchangerObservable<TReq, TRes> Switch<TReq, TRes>(this Observable<TReq> current, Subject<TRes> next) => new(current, next);
    }
}