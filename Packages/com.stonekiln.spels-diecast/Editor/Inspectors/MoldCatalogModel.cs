using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Catalogs.Entries;
using DIecast.Prefabs.Molds;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor.Inspectors
{
    /// <summary>管理ウィンドウの1行。正本は Prefab の MoldMetadata と生成済みのカタログで、独自の記録は持たない。</summary>
    internal sealed class MoldRow
    {
        internal string Path;
        internal string AssetPath;
        internal MoldMetadata Metadata;
        internal MoldScriptState State;
        internal Type Candidate;
        /// <summary>この Mold を生成する部品と、そのフィールド（カタログの依存関係）。</summary>
        internal readonly List<string> Spawners = new();
    }

    internal static class MoldCatalogModel
    {
        internal static List<MoldRow> Collect()
        {
            List<MoldRow> rows = new();
            string root = MoldBaker.PrefabRoot;
            if (!AssetDatabase.IsValidFolder(root)) return rows;
            HashSet<string> pending = MoldAuthoring.PendingMolds();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { root }))
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                MoldRow row = new()
                {
                    AssetPath = assetPath,
                    Path = assetPath.Substring(root.Length + 1, assetPath.Length - root.Length - 1 - ".prefab".Length),
                    Metadata = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath).GetComponent<MoldMetadata>()
                };
                row.State = MoldAuthoring.StateOf(row.Metadata, row.Path, pending, out row.Candidate);
                rows.Add(row);
            }
            AddSpawners(rows);
            return rows.OrderBy(row => row.Path, StringComparer.Ordinal).ToList();
        }

        static void AddSpawners(List<MoldRow> rows)
        {
            if (!AssetDatabase.IsValidFolder(MoldBaker.GeneratedRoot)) return;
            Dictionary<string, MoldRow> byPath = rows.ToDictionary(row => row.Path, StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:PrefabCatalog", new[] { MoldBaker.GeneratedRoot }))
            {
                PrefabCatalog catalog = AssetDatabase.LoadAssetAtPath<PrefabCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (MoldDependency dependency in catalog.Dependencies)
                {
                    string spawner = dependency.Source + " → " + dependency.Member;
                    if (byPath.TryGetValue(dependency.Target, out MoldRow row) && !row.Spawners.Contains(spawner)) row.Spawners.Add(spawner);
                }
            }
        }

        /// <summary>型を定義しているスクリプト。見つからなければ null（ファイル名とクラス名が違う型など）。</summary>
        internal static MonoScript ScriptOf(Type type)
        {
            if (type == null) return null;
            return AssetDatabase.FindAssets(type.Name + " t:MonoScript")
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid)))
                .FirstOrDefault(script => script && script.GetClass() == type);
        }
    }
}
