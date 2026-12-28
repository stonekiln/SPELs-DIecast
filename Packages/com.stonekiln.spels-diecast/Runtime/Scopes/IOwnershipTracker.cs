using UnityEngine;

namespace DIecast.Scopes
{
    /// <summary>
    /// Transform の親を移した対象の、表示と破棄をこのスコープに預ける窓口。
    /// スコープの部品に DI で注入して使う。
    /// </summary>
    public interface IOwnershipTracker
    {
        /// <summary>
        /// 対象を預ける。すでに表示中なら、対象はすぐに今の表示へ合わせられる。
        /// 同じ対象を同じ指定で預け直しても何も起きず、違う指定なら例外になる（先に <see cref="Untrack"/> で外す）。
        /// </summary>
        void Track(GameObject target, OwnedLifetime lifetime = OwnedLifetime.Scope, OwnedVisibility visibility = OwnedVisibility.Follow);

        /// <summary>預けた対象を外す。破棄も表示の変更もしない。預かっていなければ false。</summary>
        bool Untrack(GameObject target);
    }

    /// <summary>預けた対象を、いつ破棄するか。</summary>
    public enum OwnedLifetime
    {
        /// <summary>スコープが破棄されるとき。プールへ返っても残る。</summary>
        Scope,
        /// <summary>今の使用が終わるとき（プールへの返却を含む）。使用の最中にだけ指定できる。</summary>
        Usage
    }

    /// <summary>スコープの表示が変わったとき、預けた対象をどうするか。</summary>
    public enum OwnedVisibility
    {
        /// <summary>表示で active、非表示で inactive にする。</summary>
        Follow,
        /// <summary>非表示で inactive にし、表示では預けたときの状態へ戻す（閉じたまま始まるポップアップなど）。</summary>
        Restore,
        /// <summary>触らない。破棄だけを任せる。</summary>
        Manual
    }
}
