using System;
using System.Collections.Generic;

namespace DIecast.Prefabs
{
    /// <summary>
    /// シリアライズされた配列を、読み取り専用の窓として返す。
    /// IReadOnlyList として配列をそのまま返すと、利用者が配列へキャストして中身を差し替えられる（Bake 済みの対応表や DI 登録の元が変わる）。
    /// 窓は配列ごとに1回だけ作る。Unity のデシリアライズは配列そのものを差し替えるので、元の配列の参照が変わったときは作り直す。
    /// </summary>
    internal static class ReadOnlyViews
    {
        internal static IReadOnlyList<T> Of<T>(T[] source, ref T[] viewedSource, ref IReadOnlyList<T> view)
        {
            if (view == null || !ReferenceEquals(viewedSource, source))
            {
                viewedSource = source;
                view = source == null ? Array.AsReadOnly(Array.Empty<T>()) : Array.AsReadOnly(source);
            }
            return view;
        }

        internal static IReadOnlyList<T> Of<T>(List<T> source, ref List<T> viewedSource, ref IReadOnlyList<T> view)
        {
            if (view == null || !ReferenceEquals(viewedSource, source))
            {
                viewedSource = source;
                view = (source ?? new List<T>()).AsReadOnly();
            }
            return view;
        }
    }
}
