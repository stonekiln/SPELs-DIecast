using DIecast.Prefabs.Catalogs.Entries;
using DIecast.Prefabs.Molds;
using System;
using System.Collections.Generic;
using UnityEngine;
using DIecast.Scopes.Messages;

namespace DIecast.Prefabs.Catalogs
{
    [Obsolete("Load Molds with MoldObjects.Load, and read ai/index.json (AI output) for the list. In tests, use MoldTestHost.WithCatalog. PrefabCatalog becomes internal in 2.0.0.")]
    public sealed class PrefabCatalog : ScriptableObject
    {
        [SerializeField, HideInInspector] MoldEntry[] entries = Array.Empty<MoldEntry>();
        [SerializeField, HideInInspector] MoldDependency[] dependencies = Array.Empty<MoldDependency>();
        Dictionary<string, MoldMetadata> lookup;
        // 読み取り専用の窓は、配列ごとに1回だけ作る（配列を IReadOnlyList のまま返すと、キャストで差し替えられる）。
        [NonSerialized] MoldEntry[] viewedEntries;
        [NonSerialized] IReadOnlyList<MoldEntry> entriesView;
        [NonSerialized] MoldDependency[] viewedDependencies;
        [NonSerialized] IReadOnlyList<MoldDependency> dependenciesView;
        public IReadOnlyList<MoldEntry> Entries => ReadOnlyViews.Of(entries, ref viewedEntries, ref entriesView);
        public IReadOnlyList<MoldDependency> Dependencies => ReadOnlyViews.Of(dependencies, ref viewedDependencies, ref dependenciesView);
        public MoldMetadata Get(string path) => GetNormalized(MoldPath.Normalize(path));
        // Bake が正規化して保存したパス（FactoryBinding.Path）用。検査と文字列の再構築を省く。外から渡るパスは Get を使う。
        internal MoldMetadata GetNormalized(string path)
        {
            if (lookup == null)
            {
                Dictionary<string, MoldMetadata> next = new(StringComparer.Ordinal);
                foreach (MoldEntry entry in entries)
                {
                    if (entry == null || !entry.Prefab) throw new InvalidOperationException(SpelsMessage.Format(37, "A catalog entry has no Mold reference."));
                    string entryPath = MoldPath.Normalize(entry.Path);
                    if (!next.TryAdd(entryPath, entry.Prefab))
                        throw new InvalidOperationException(SpelsMessage.Format(38, "The Mold path is duplicated: " + entry.Path));
                }
                lookup = next;
            }
            return lookup.TryGetValue(path, out MoldMetadata prefab) && prefab
                ? prefab : throw new InvalidOperationException(SpelsMessage.Format(39, "The Mold is not in the runtime catalog: " + path));
        }
#if UNITY_EDITOR
        public void EditorSetEntries(MoldEntry[] entries, MoldDependency[] dependencies = null)
        { this.entries = entries; this.dependencies = dependencies ?? Array.Empty<MoldDependency>(); lookup = null; }
#endif
    }

    public static class MoldPath
    {
        static readonly char[] InvalidSegmentCharacters = { ':', '*', '?', '"', '<', '>', '|' };

        public static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException(SpelsMessage.Format(40, "A Mold path cannot be empty."), nameof(path));
            path = path.Replace('\\', '/');
            if (path != path.Trim() || path.StartsWith("/") || path.EndsWith("/") || path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException(SpelsMessage.Format(41, "A Mold path must be a relative path without a file extension: " + path));
            foreach (string segment in path.Split('/'))
            {
                if (segment.Length == 0 || segment == "." || segment == ".." || segment.IndexOfAny(InvalidSegmentCharacters) >= 0)
                    throw new ArgumentException(SpelsMessage.Format(42, "The Mold path is invalid: " + path));
            }
            return path;
        }
    }
}
