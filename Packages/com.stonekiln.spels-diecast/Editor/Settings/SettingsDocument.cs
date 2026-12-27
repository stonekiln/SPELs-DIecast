using System;
using DIecast.Editor.Json;

namespace DIecast.Editor.Settings
{
    /// <summary>
    /// 設定ファイルの中身。このパッケージが知らないキーを、読んで書き戻しても残す。
    /// 新しい版で増えたキーや、利用者・別の道具が足したキーを、古い版や別の設定の保存が消さないため。
    /// "ai.enabled" のような点区切りの名前は、入れ子のオブジェクト { "ai": { "enabled": … } } を指す。
    /// </summary>
    internal sealed class SettingsDocument
    {
        readonly JsonObject root;

        SettingsDocument(JsonObject root) => this.root = root;

        /// <summary>何も指定していない状態か。ファイルを置く意味が無いので、保存側はファイルを消す。</summary>
        internal bool IsEmpty => root.Count == 0;

        internal static SettingsDocument Empty() => new(new JsonObject());

        internal static SettingsDocument Parse(string text)
        {
            if (JsonText.Parse(text) is JsonObject item) return new SettingsDocument(item);
            throw new FormatException("the top level must be an object.");
        }

        internal string ToText() => JsonText.Write(root);

        /// <summary>キーが無い、または null なら false。型が違うときは、黙って既定値にせず例外にして、呼び出し側が知らせる。</summary>
        internal bool TryGet<T>(string name, out T value)
        {
            value = default;
            JsonObject holder = Holder(name, out string key, create: false);
            if (holder == null || !holder.TryGetValue(key, out object raw) || raw == null) return false;
            if (raw is not T typed)
                throw new FormatException(name + " must be " + (typeof(T) == typeof(bool) ? "true or false" : "a string") + ".");
            value = typed;
            return true;
        }

        internal void Set(string name, object value)
            => Holder(name, out string key, create: true)[key] = value;

        /// <summary>既定値に戻す。空になった入れ子のオブジェクトも残さない。</summary>
        internal void Reset(string name)
        {
            JsonObject holder = Holder(name, out string key, create: false);
            if (holder == null || !holder.Remove(key)) return;
            int dot = name.IndexOf('.');
            if (dot >= 0 && holder.Count == 0) root.Remove(name.Substring(0, dot));
        }

        JsonObject Holder(string name, out string key, bool create)
        {
            int dot = name.IndexOf('.');
            key = dot < 0 ? name : name.Substring(dot + 1);
            if (dot < 0) return root;
            string group = name.Substring(0, dot);
            if (root.TryGetValue(group, out object raw) && raw != null)
                return raw as JsonObject ?? throw new FormatException(group + " must be an object.");
            if (!create) return null;
            var item = new JsonObject();
            root[group] = item;
            return item;
        }
    }
}
