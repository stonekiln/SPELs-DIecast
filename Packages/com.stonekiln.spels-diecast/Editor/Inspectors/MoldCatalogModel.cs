#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Catalogs.Entries;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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

        /// <summary>スコープ型が Register を書いていない（自動登録だけを使う）か。途中の基底クラスが書いていれば false。</summary>
        internal static bool UsesDefaultRegister(Type scopeType)
            => scopeType.GetMethod("Register", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(ComponentRegister) }, null)
                ?.DeclaringType == typeof(LifetimeObject);

        /// <summary>部品の登録のしかたを、読み取り専用の文にする。スコープ型が無ければ null。</summary>
        internal static string DescribeRegistration(MoldMetadata metadata)
        {
            Type scopeType = metadata ? metadata.ScopeType : null;
            if (scopeType == null || !typeof(LifetimeObject).IsAssignableFrom(scopeType)) return null;
            if (!UsesDefaultRegister(scopeType))
                return "Hand-written in Register. Components are registered automatically only if it also calls base.Register.";
            MonoBehaviour[] components = metadata.ComponentArray;
            string registered = Names(metadata.AutoComponentArray.Select(index => components[index]));
            string skipped = Names(components.Where((component, index) => component && MoldMetadata.IsAutoRegistrable(component)
                && !metadata.AutoComponentArray.Contains(index)));
            string text = "Automatic: " + (registered.Length == 0 ? "no component" : registered);
            return skipped.Length == 0 ? text : text + ". Not registered because there are two or more: " + skipped;
        }

        static string Names(IEnumerable<MonoBehaviour> components)
            => string.Join(", ", components.Where(component => component).Select(component => component.GetType().Name).Distinct());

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
