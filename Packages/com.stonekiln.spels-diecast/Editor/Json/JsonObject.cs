using System.Collections;
using System.Collections.Generic;

namespace DIecast.Editor.Json
{
    /// <summary>
    /// キーの順番を保つ JSON のオブジェクト。
    /// 設定ファイルは人と git が読むので、知らないキーも順番も、書き戻しで変えないために使う（JsonUtility は知らないキーを捨てる）。
    /// 値は string・bool・null・<see cref="JsonNumber"/>・<see cref="JsonObject"/>・<see cref="JsonArray"/> のどれか。
    /// </summary>
    internal sealed class JsonObject : IEnumerable<KeyValuePair<string, object>>
    {
        readonly List<string> order = new();
        readonly Dictionary<string, object> values = new(System.StringComparer.Ordinal);

        internal int Count => order.Count;

        /// <summary>同じキーへの代入は値だけを替え、位置は変えない。</summary>
        internal object this[string key]
        {
            get => values[key];
            set
            {
                if (!values.ContainsKey(key)) order.Add(key);
                values[key] = value;
            }
        }

        internal bool TryGetValue(string key, out object value) => values.TryGetValue(key, out value);

        internal bool Remove(string key)
        {
            if (!values.Remove(key)) return false;
            order.Remove(key);
            return true;
        }

        // コレクション初期化子（new JsonObject { { "id", value } }）で書けるようにする。
        internal void Add(string key, object value) => this[key] = value;

        public IEnumerator<KeyValuePair<string, object>> GetEnumerator()
        {
            foreach (string key in order) yield return new KeyValuePair<string, object>(key, values[key]);
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    internal sealed class JsonArray : List<object>
    {
        internal JsonArray() { }
        internal JsonArray(IEnumerable<object> items) : base(items) { }
    }

    /// <summary>数値は読んだ文字列のまま持つ。double へ変換すると、書き戻したときに桁や表記（1.0 など）が変わるため。</summary>
    internal readonly struct JsonNumber
    {
        internal string Token { get; }
        internal JsonNumber(string token) => Token = token;
        internal JsonNumber(long value) => Token = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        public override string ToString() => Token;
    }
}
