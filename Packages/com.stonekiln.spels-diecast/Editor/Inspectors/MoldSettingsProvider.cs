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
            EditorGUILayout.LabelField("Mold を置くフォルダ", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "このフォルダの下の Prefab が Mold になります。変更は " + MoldSettings.FilePath + " に保存され、チームで共有されます。" +
                "未設定のときは " + MoldSettings.DefaultPrefabRoot + " を使います。", MessageType.None);
            using (new EditorGUILayout.HorizontalScope())
            {
                editingPrefabRoot = EditorGUILayout.TextField(editingPrefabRoot);
                if (GUILayout.Button("選択…", GUILayout.Width(64))) editingPrefabRoot = PickFolder(editingPrefabRoot);
            }
            bool isValid = MoldSettings.TryNormalize(editingPrefabRoot, out string normalized, out string error);
            if (!isValid) EditorGUILayout.HelpBox(error, MessageType.Error);
            else if (!AssetDatabase.IsValidFolder(normalized)) EditorGUILayout.HelpBox("このフォルダはまだありません。作成すると Mold を置けます。", MessageType.Warning);
            EditorGUILayout.LabelField("生成物のフォルダ（固定）", MoldBaker.GeneratedRoot);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!isValid || normalized == MoldSettings.PrefabRoot))
                {
                    if (GUILayout.Button("適用")) MoldSettings.SavePrefabRoot(normalized);
                }
                if (GUILayout.Button("既定に戻す")) editingPrefabRoot = MoldSettings.DefaultPrefabRoot;
            }
            EditorGUILayout.HelpBox("フォルダを変えたら、メニューの SPELs-DIecast/Rebuild open scenes で開いているシーンを再生成してください。", MessageType.Info);
        }

        static string PickFolder(string current)
        {
            string picked = EditorUtility.OpenFolderPanel("Mold を置くフォルダ", Application.dataPath, string.Empty);
            if (string.IsNullOrEmpty(picked)) return current;
            string projectRoot = System.IO.Path.GetDirectoryName(Application.dataPath).Replace('\\', '/') + "/";
            picked = picked.Replace('\\', '/');
            return picked.StartsWith(projectRoot, System.StringComparison.Ordinal) ? picked.Substring(projectRoot.Length) : current;
        }
    }
}
