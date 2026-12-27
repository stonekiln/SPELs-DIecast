using DIecast.Editor.Settings;
using DIecast.Prefabs;
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Catalogs.Entries;
using DIecast.Prefabs.Molds;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor.Inspectors
{
    public sealed class MoldCatalogWindow : EditorWindow
    {
        Vector2 scroll;
        string[] stray = System.Array.Empty<string>();
        string[] sceneless = System.Array.Empty<string>();
        [MenuItem("SPELs-DIecast/Mold catalog")]
        static void Open() => GetWindow<MoldCatalogWindow>("Mold catalog");
        void OnGUI()
        {
            if (GUILayout.Button("Rebuild (open scenes)")) MoldBaker.RebuildOpenScenes();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (AssetDatabase.IsValidFolder(MoldBaker.PrefabRoot))
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { MoldBaker.PrefabRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                EditorGUILayout.ObjectField(path.Substring(MoldBaker.PrefabRoot.Length + 1), AssetDatabase.LoadAssetAtPath<GameObject>(path), typeof(GameObject), false);
            }
            EditorGUILayout.Space();
            if (AssetDatabase.IsValidFolder(MoldBaker.GeneratedRoot))
            {
                foreach (string guid in AssetDatabase.FindAssets("t:PrefabCatalog", new[] { MoldBaker.GeneratedRoot }))
                {
                    PrefabCatalog catalog = AssetDatabase.LoadAssetAtPath<PrefabCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                    EditorGUILayout.LabelField(catalog.name, EditorStyles.boldLabel);
                    foreach (MoldEntry entry in catalog.Entries)
                    {
                        EditorGUILayout.ObjectField(entry.Path, entry.Prefab, typeof(MoldMetadata), false);
                        foreach (MoldDependency dependency in catalog.Dependencies.Where(dependency => dependency.Target == entry.Path))
                            EditorGUILayout.LabelField("  " + dependency.Source + " → " + dependency.Member, EditorStyles.wordWrappedLabel);
                    }
                }
            }
            DrawLeftovers("Outside the generated folder (not used)", stray);
            DrawLeftovers("The scene no longer exists", sceneless);
            EditorGUILayout.EndScrollView();
        }

        // 消してよいかは利用者にしか分からない（別ブランチのシーンのものかもしれない）ので、示すだけで消さない。
        static void DrawLeftovers(string title, string[] paths)
        {
            if (paths.Length == 0) return;
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(title, MessageType.Warning);
            foreach (string path in paths)
                EditorGUILayout.ObjectField(path, AssetDatabase.LoadAssetAtPath<PrefabCatalog>(path), typeof(PrefabCatalog), false);
        }

        // 描画のたびにプロジェクト全体を検索しない。資産が増減したときと、窓に戻ったときだけ調べ直す。
        void OnEnable() => FindLeftovers();
        void OnFocus() => FindLeftovers();
        void OnProjectChange()
        {
            FindLeftovers();
            Repaint();
        }

        void FindLeftovers()
        {
            stray = GeneratedCatalogs.FindStray(MoldBaker.GeneratedRoot);
            sceneless = GeneratedCatalogs.FindSceneless();
        }
    }
}
