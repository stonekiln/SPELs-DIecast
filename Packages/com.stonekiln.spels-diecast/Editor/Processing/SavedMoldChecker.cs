#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using System;
using System.Collections.Generic;
using System.Linq;
using DIecast.Editor.Reports;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor.Processing
{
    // Prefab・シーンを保存した直後に、保存した資産だけを検査する（ai.enabled のときだけ）。
    // スクリプトから Prefab を組み立てると、参照先を先に壊して空のまま保存しても、Play まで誰も気づかないため。
    // OnWillSaveAssets は保存の前に呼ばれるので、覚えておき、保存と取り込みが済んでから調べる。
    sealed class SavedMoldChecker : AssetModificationProcessor
    {
        static readonly HashSet<string> pending = new(StringComparer.Ordinal);

        static string[] OnWillSaveAssets(string[] paths)
        {
            // 事前生成が自分で保存した分は、そこで検査が済んでいる。
            if (!MoldSettings.AiEnabled || MoldBaker.Baking) return paths;
            string prefabFolder = MoldBaker.PrefabRoot + "/";
            foreach (string path in paths)
            {
                bool isMold = path.StartsWith(prefabFolder, StringComparison.Ordinal) && path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase);
                if (isMold || path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) pending.Add(path);
            }
            if (pending.Count != 0)
            {
                EditorApplication.delayCall -= Check;
                EditorApplication.delayCall += Check;
            }
            return paths;
        }

        static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || MoldBaker.Baking) return;
            string[] targets = pending.Where(AssetDatabase.AssetPathExists).ToArray();
            pending.Clear();
            if (targets.Length == 0) return;
            try
            {
                ValidationReport report = MoldValidator.ValidateAssets(targets);
                if (report.HasErrors) MoldReportMenu.Log(report);
            }
            catch (Exception exception) { Debug.LogException(exception); }
        }
    }
}
