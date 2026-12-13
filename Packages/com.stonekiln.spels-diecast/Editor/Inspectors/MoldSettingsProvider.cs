using UnityEditor;
using UnityEngine;

namespace DIecast.Editor.Inspectors
{
    /// <summary>Project Settings に Mold を置くフォルダの設定を出す。</summary>
    static class MoldSettingsProvider
    {
        static string editingPrefabRoot;

        [SettingsProvider]
        static SettingsProvider Create() => new("Project/SPELs-DIecast", SettingsScope.Project)
        {
            label = "SPELs-DIecast",
            keywords = new[] { "SPELs-DIecast", "DIecast", "Mold", "Prefab" },
            activateHandler = (_, _) => editingPrefabRoot = MoldSettings.PrefabRoot,
            guiHandler = _ => Draw()
        };

        static void Draw()
        {
            editingPrefabRoot ??= MoldSettings.PrefabRoot;
            EditorGUILayout.LabelField("Mold folder", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Prefabs under this folder become Molds. Changes are saved to " + MoldSettings.FilePath + " and shared with the team. " +
                "When it is not set, " + MoldSettings.DefaultPrefabRoot + " is used.", MessageType.None);
            using (new EditorGUILayout.HorizontalScope())
            {
                editingPrefabRoot = EditorGUILayout.TextField(editingPrefabRoot);
                if (GUILayout.Button("Select...", GUILayout.Width(64))) editingPrefabRoot = PickFolder(editingPrefabRoot);
            }
            bool isValid = MoldSettings.TryNormalize(editingPrefabRoot, out string normalized, out string error);
            if (!isValid) EditorGUILayout.HelpBox(error, MessageType.Error);
            else if (!AssetDatabase.IsValidFolder(normalized))
            {
                EditorGUILayout.HelpBox("This folder does not exist yet. Create it to place Molds.", MessageType.Warning);
                if (GUILayout.Button("Create folder...")) ConfirmAndCreate(normalized);
            }
            EditorGUILayout.LabelField("Generated folder (fixed)", MoldBaker.GeneratedRoot);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!isValid || normalized == MoldSettings.PrefabRoot))
                {
                    if (GUILayout.Button("Apply") && ConfirmAndCreate(normalized)) MoldSettings.SavePrefabRoot(normalized);
                }
                if (GUILayout.Button("Reset to default")) editingPrefabRoot = MoldSettings.DefaultPrefabRoot;
            }
            EditorGUILayout.HelpBox("After changing the folder, run SPELs-DIecast > Rebuild open scenes to rebuild the open scenes.", MessageType.Info);
        }

        // 設定したのにフォルダが無いと、Mold を置く場所が分からないまま止まる。作るかどうかは利用者に確認し、断られたら何も変えない。
        static bool ConfirmAndCreate(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return true;
            if (!EditorUtility.DisplayDialog("Create Mold folder", path + " does not exist yet. Create it?", "Create", "Cancel")) return false;
            MoldSettings.EnsureFolder(path);
            return true;
        }

        static string PickFolder(string current)
        {
            string picked = EditorUtility.OpenFolderPanel("Mold folder", Application.dataPath, string.Empty);
            if (string.IsNullOrEmpty(picked)) return current;
            string projectRoot = System.IO.Path.GetDirectoryName(Application.dataPath).Replace('\\', '/') + "/";
            picked = picked.Replace('\\', '/');
            return picked.StartsWith(projectRoot, System.StringComparison.Ordinal) ? picked.Substring(projectRoot.Length) : current;
        }
    }
}
