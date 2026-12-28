using System;
using DIecast.Editor.Settings;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor.Inspectors
{
    /// <summary>Project Settings に、Mold を置くフォルダと生成物を置くフォルダの設定を出す。</summary>
    static class MoldSettingsProvider
    {
        static string editingPrefabRoot;
        static string editingGeneratedRoot;
        static string editingAiOutputRoot;
        static string failure;

        [SettingsProvider]
        static SettingsProvider Create() => new("Project/SPELs-DIecast", SettingsScope.Project)
        {
            label = "SPELs-DIecast",
            keywords = new[] { "SPELs-DIecast", "DIecast", "Mold", "Prefab", "Generated", "AI", "Export", "Script", "Namespace" },
            activateHandler = (_, _) => Load(),
            guiHandler = _ => Draw()
        };

        static void Load()
        {
            editingPrefabRoot = MoldSettings.PrefabRoot;
            editingGeneratedRoot = MoldSettings.GeneratedRoot;
            editingAiOutputRoot = null;
            failure = null;
        }

        static void Draw()
        {
            if (editingPrefabRoot == null) Load();
            EditorGUILayout.HelpBox(
                "Changes are saved to " + MoldSettings.FilePath + " and shared with the team.", MessageType.None);

            EditorGUILayout.LabelField("Mold folder", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Prefabs under this folder become Molds. Default: " + MoldSettings.DefaultPrefabRoot, EditorStyles.wordWrappedMiniLabel);
            editingPrefabRoot = FolderField("Mold folder", editingPrefabRoot);
            bool isGeneratedKept = editingGeneratedRoot == MoldSettings.GeneratedRoot;
            bool isPrefabRootValid = MoldSettings.TryNormalizePrefabRoot(editingPrefabRoot, isGeneratedKept ? MoldSettings.GeneratedRoot : string.Empty,
                out string prefabRoot, out string prefabRootError);
            if (!isPrefabRootValid) EditorGUILayout.HelpBox(prefabRootError, MessageType.Error);
            else if (!AssetDatabase.IsValidFolder(prefabRoot))
            {
                EditorGUILayout.HelpBox("This folder does not exist yet. Create it to place Molds.", MessageType.Warning);
                if (GUILayout.Button("Create folder...")) ConfirmAndCreate(prefabRoot);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Generated folder", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Holds one catalog per scene. Commit it. Existing catalogs are moved, so scene references are kept. Default: "
                + MoldSettings.DefaultGeneratedRoot, EditorStyles.wordWrappedMiniLabel);
            editingGeneratedRoot = FolderField("Generated folder", editingGeneratedRoot);
            string generatedRoot = MoldSettings.GeneratedRoot;
            bool isGeneratedRootValid = isGeneratedKept;
            if (!isGeneratedKept && isPrefabRootValid)
            {
                isGeneratedRootValid = MoldSettings.TryNormalizeGeneratedRoot(editingGeneratedRoot, prefabRoot, out generatedRoot, out string generatedRootError);
                if (!isGeneratedRootValid) EditorGUILayout.HelpBox(generatedRootError, MessageType.Error);
            }

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                bool isChanged = prefabRoot != MoldSettings.PrefabRoot || generatedRoot != MoldSettings.GeneratedRoot;
                using (new EditorGUI.DisabledScope(!isPrefabRootValid || !isGeneratedRootValid || !isChanged || EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button("Apply")) Apply(prefabRoot, generatedRoot);
                }
                if (GUILayout.Button("Reset to default"))
                {
                    editingPrefabRoot = MoldSettings.DefaultPrefabRoot;
                    editingGeneratedRoot = MoldSettings.DefaultGeneratedRoot;
                }
            }
            if (failure != null) EditorGUILayout.HelpBox(failure, MessageType.Error);
            DrawAi();
            DrawScripts();
            EditorGUILayout.HelpBox("After changing a folder, run SPELs-DIecast > Rebuild open scenes to rebuild the open scenes.", MessageType.Info);
        }

        // 切り替えはその場で保存する。オフの間は、置き場所の欄も出さない。
        static void DrawAi()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("AI support", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Writes the list and contents of Molds as JSON, for tools that cannot open the Editor, and checks Molds and scenes when they are saved. Off by default.",
                EditorStyles.wordWrappedMiniLabel);
            bool isEnabled = EditorGUILayout.Toggle("Enable", MoldSettings.AiEnabled);
            bool exportOnBake = MoldSettings.AiExportOnBake;
            string outputRoot = editingAiOutputRoot ??= MoldSettings.AiOutputRoot;
            if (isEnabled && MoldSettings.AiEnabled)
            {
                exportOnBake = EditorGUILayout.Toggle("Export on every rebuild", exportOnBake);
                outputRoot = editingAiOutputRoot = EditorGUILayout.DelayedTextField("Output folder", outputRoot);
                DrawContextFile();
            }
            if (isEnabled == MoldSettings.AiEnabled && exportOnBake == MoldSettings.AiExportOnBake && outputRoot == MoldSettings.AiOutputRoot) return;
            try
            {
                // 既定の場所のままなら、キーを書かない（生成先を変えたとき、一緒に付いていくように）。
                MoldSettings.SaveAi(isEnabled, exportOnBake, outputRoot == MoldSettings.GeneratedRoot + "/ai" ? null : outputRoot);
                failure = null;
            }
            catch (Exception exception) { failure = exception.Message; }
            editingAiOutputRoot = null;
        }

        static void DrawContextFile()
        {
            string path = EditorGUILayout.DelayedTextField(new GUIContent("Context file",
                "For example AGENTS.md. Only the lines between <!-- spels:begin --> and <!-- spels:end --> are replaced with the list of Molds."),
                MoldSettings.AiContextFile);
            if (path == MoldSettings.AiContextFile) return;
            try
            {
                MoldSettings.SaveAiContextFile(path);
                failure = null;
            }
            catch (Exception exception) { failure = exception.Message; }
        }

        static void DrawScripts()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Script generation", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Default folder and namespace of the scripts generated in the Mold catalog. {name} is replaced by the Prefab name. Default folder: "
                + MoldSettings.DefaultScriptFolder, EditorStyles.wordWrappedMiniLabel);
            string folder = EditorGUILayout.DelayedTextField("Script folder", MoldSettings.ScriptFolder);
            string scriptNamespace = EditorGUILayout.DelayedTextField("Script namespace", MoldSettings.ScriptNamespace);
            if (folder == MoldSettings.ScriptFolder && scriptNamespace == MoldSettings.ScriptNamespace) return;
            try
            {
                MoldSettings.SaveScripts(folder, scriptNamespace);
                failure = null;
            }
            catch (Exception exception) { failure = exception.Message; }
        }

        // 例外のまま IMGUI の外へ出すと、画面の描画が崩れて理由が読めないので、欄の下に出す。
        static void Apply(string prefabRoot, string generatedRoot)
        {
            string previousGeneratedRoot = MoldSettings.GeneratedRoot;
            try
            {
                if (!ConfirmAndCreate(prefabRoot)) return;
                MoldSettings.SaveFolders(prefabRoot, generatedRoot);
                Load();
            }
            catch (Exception exception)
            {
                failure = exception.Message;
                Debug.LogException(exception);
                return;
            }
            if (generatedRoot != previousGeneratedRoot) OfferToDeleteEmpty(previousGeneratedRoot);
        }

        // 空になった古いフォルダは、残っていても害は無い。.gitignore などと合わせて片付けたい利用者だけが消す。
        static void OfferToDeleteEmpty(string folder)
        {
            if (!GeneratedCatalogs.IsEmptyFolder(folder)) return;
            if (EditorUtility.DisplayDialog("Delete empty folder", folder + " is empty now. Delete it?", "Delete", "Keep")) AssetDatabase.DeleteAsset(folder);
        }

        // 設定したのにフォルダが無いと、Mold を置く場所が分からないまま止まる。作るかどうかは利用者に確認し、断られたら何も変えない。
        static bool ConfirmAndCreate(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return true;
            if (!EditorUtility.DisplayDialog("Create Mold folder", path + " does not exist yet. Create it?", "Create", "Cancel")) return false;
            MoldSettings.EnsureFolder(path);
            return true;
        }

        static string FolderField(string title, string current)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                current = EditorGUILayout.TextField(current);
                return GUILayout.Button("Select...", GUILayout.Width(64)) ? PickFolder(title, current) : current;
            }
        }

        static string PickFolder(string title, string current)
        {
            string picked = EditorUtility.OpenFolderPanel(title, Application.dataPath, string.Empty);
            if (string.IsNullOrEmpty(picked)) return current;
            string projectRoot = System.IO.Path.GetDirectoryName(Application.dataPath).Replace('\\', '/') + "/";
            picked = picked.Replace('\\', '/');
            return picked.StartsWith(projectRoot, StringComparison.Ordinal) ? picked.Substring(projectRoot.Length) : current;
        }
    }
}
