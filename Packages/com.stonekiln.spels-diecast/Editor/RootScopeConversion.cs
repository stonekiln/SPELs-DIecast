#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using System;
using System.Collections.Generic;
using DIecast.Prefabs.Molds;
using DIecast.Scopes.Messages;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor
{
    // Mold ごとの「ルートをスコープにする」を、まとめて入れる。2.0.0 でこの形だけになるので、先に切り替えて確かめられるようにする。
    static class RootScopeConversion
    {
        const string MenuPath = "SPELs-DIecast/Use the root as the scope in all Molds";

        [MenuItem(MenuPath)]
        static void ConvertFromMenu()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException(SpelsMessage.Format(78, "Run this in Edit Mode."));
            if (!EditorUtility.DisplayDialog("SPELs-DIecast",
                "Turn on \"Use root as scope\" in every Mold under " + MoldBaker.PrefabRoot + "? This rewrites the Prefabs.", "Turn on", "Cancel")) return;
            Debug.Log("[SPELs-DIecast] Turned on \"Use root as scope\" in " + Convert(MoldBaker.Index().Values).Count + " Mold(s).");
        }

        /// <summary>まだ入っていない Mold に入れて保存し、書き換えた資産のパスを返す。</summary>
        internal static IReadOnlyList<string> Convert(IEnumerable<string> assetPaths)
        {
            List<string> changed = new();
            foreach (string assetPath in assetPaths)
            {
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (!asset || !asset.TryGetComponent(out MoldMetadata current) || current.RootIsScope) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(assetPath);
                try
                {
                    root.GetComponent<MoldMetadata>().EditorSetRootIsScope(true);
                    MoldBaker.WrittenPrefabs.Add(assetPath);
                    PrefabUtility.SaveAsPrefabAsset(root, assetPath);
                    changed.Add(assetPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            return changed;
        }
    }
}
