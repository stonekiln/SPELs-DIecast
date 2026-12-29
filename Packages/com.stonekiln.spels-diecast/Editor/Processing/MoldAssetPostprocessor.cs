#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor.Processing
{
    // Import中にPrefabを保存せず、AssetDatabaseの処理が終了してから更新する。
    [InitializeOnLoad]
    sealed class MoldAssetPostprocessor : AssetPostprocessor
    {
        static bool scheduled;
        static MoldAssetPostprocessor() => Schedule();

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool externalChange = false;
            // PrefabRoot は設定ファイルの更新日時を見るので、取り込んだパスごとではなく1回だけ読む。
            string prefabFolder = MoldBaker.PrefabRoot + "/";
            foreach (string path in imported.Concat(deleted).Concat(moved).Concat(movedFrom))
            {
                if (path.StartsWith(prefabFolder, StringComparison.Ordinal) && path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    externalChange |= !MoldBaker.WrittenPrefabs.Remove(path);
            }
            if (externalChange) Schedule();
        }

        static void Schedule()
        {
            if (scheduled) return;
            scheduled = true;
            EditorApplication.delayCall += Refresh;
        }

        static void Refresh()
        {
            scheduled = false;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            try { MoldBaker.RefreshPrefabs(); }
            catch (Exception exception) { Debug.LogException(exception); }
        }
    }
}
