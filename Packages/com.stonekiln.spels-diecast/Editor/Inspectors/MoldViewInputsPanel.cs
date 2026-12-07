using DIecast.Prefabs.Molds;
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DIecast.Editor.Inspectors
{
    // Mold のルートで、この Mold(DI スコープ)に含まれる IViewBindable の入力を一覧し、全部まとめてプレビューする。
    // 一覧の範囲は MoldMetadata が持つ部品の範囲で、DI 全体のルートから見た一覧ではない。
    sealed class MoldViewInputsPanel
    {
        readonly MoldMetadata metadata;
        string openError;
        bool showDiagnostics;

        internal MoldViewInputsPanel(MoldMetadata metadata)
        {
            this.metadata = metadata;
        }

        internal void Draw()
        {
            if (metadata.ViewInputs.Count == 0)
            {
                EditorGUILayout.HelpBox("表示入力を持つ部品（IViewBindable）はありません。", MessageType.None);
                return;
            }

            bool canPreview = CanPreview();
            bool isPreviewing = MoldScenePreview.IsPreviewing(metadata);
            if (!canPreview)
                EditorGUILayout.HelpBox("Edit Mode で Mold を Prefab モードで開くと、全部まとめてプレビューできます。", MessageType.Info);

            using (new EditorGUI.DisabledScope(!canPreview))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("全部プレビュー"))
                    {
                        Open();
                        GUIUtility.ExitGUI();
                    }
                    using (new EditorGUI.DisabledScope(!isPreviewing))
                    {
                        if (GUILayout.Button("元に戻す"))
                        {
                            openError = null;
                            MoldScenePreview.Close();
                            GUIUtility.ExitGUI();
                        }
                    }
                }
            }

            DrawStatus(canPreview, isPreviewing);
            DrawRows(canPreview && isPreviewing);
        }

        bool CanPreview()
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            return !EditorApplication.isPlayingOrWillChangePlaymode
                && stage != null && stage.IsPartOfPrefabContents(metadata.gameObject);
        }

        void Open()
        {
            openError = null;
            try
            {
                MoldScenePreview.Open(metadata);
            }
            catch (Exception exception)
            {
                openError = "プレビューを表示できません。 " + exception.GetBaseException().Message;
            }
        }

        void DrawStatus(bool canPreview, bool isPreviewing)
        {
            if (openError != null) EditorGUILayout.HelpBox(openError, MessageType.Error);
            if (!isPreviewing) return;

            // 1つの部品が失敗しても残りは反映済み。どの部品が失敗したかを部品ごとに示す。
            foreach (var failure in MoldScenePreview.Failures)
                EditorGUILayout.HelpBox(failure.Component + ": " + failure.Message, MessageType.Error);
            DrawDiagnostics();
            if (canPreview)
                EditorGUILayout.HelpBox("Scene ビューに反映中です。入力や元の Prefab を変えると自動で描き直します。元に戻す、Prefab の保存、モードの終了で元の表示に戻ります。", MessageType.None);
        }

        // Scene ビューに何も出ないときの切り分け用。複製が存在するか、Hierarchy に出すと見えるかを確かめる。
        void DrawDiagnostics()
        {
            showDiagnostics = EditorGUILayout.Foldout(showDiagnostics, "診断", true);
            if (!showDiagnostics) return;
            using (new EditorGUI.IndentLevelScope())
            {
                EditorGUILayout.LabelField(MoldScenePreview.Describe(), EditorStyles.wordWrappedMiniLabel);
                bool visible = EditorGUILayout.ToggleLeft("複製を Hierarchy にも表示する", MoldScenePreview.IsCloneVisibleInHierarchy);
                if (visible != MoldScenePreview.IsCloneVisibleInHierarchy) MoldScenePreview.SetCloneVisibleInHierarchy(visible);
            }
        }

        void DrawRows(bool isPreviewing)
        {
            using var serialized = new SerializedObject(metadata);
            using var rows = serialized.FindProperty("viewInputs");
            for (int index = 0; index < metadata.ViewInputs.Count; index++)
                DrawRow(index, metadata.ViewInputs[index], rows);

            // 入力を変えたら、元の変更通知を待たずに複製の確認を依頼する。
            if (serialized.ApplyModifiedProperties() && isPreviewing) MoldScenePreview.Refresh();
        }

        static void DrawRow(int index, MoldViewInputs row, SerializedProperty rows)
        {
            string title = row.Owner ? row.Owner.GetType().Name + "  (" + row.Owner.gameObject.name + ")" : "Missing";
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            using (new EditorGUI.IndentLevelScope())
            {
                if (!string.IsNullOrEmpty(row.Error))
                {
                    EditorGUILayout.HelpBox(row.Error, MessageType.Error);
                    return;
                }

                using var binding = rows.GetArrayElementAtIndex(index);
                using var inputs = binding.FindPropertyRelative("inputs");
                for (int offset = 0; offset < row.Inputs.Count; offset++)
                    DrawInput(row.Inputs[offset], inputs.GetArrayElementAtIndex(offset));
            }
        }

        static void DrawInput(MoldViewInput input, SerializedProperty descriptor)
        {
            using (descriptor)
            {
                using var slot = descriptor.FindPropertyRelative("slot");
                using var field = slot.FindPropertyRelative("value");
                if (field == null)
                {
                    EditorGUILayout.HelpBox(input.Name + " の入力が見つかりません。Mold を再生成してください。", MessageType.Warning);
                    return;
                }
                EditorGUILayout.PropertyField(field, new GUIContent(input.Name + " (" + input.TypeName + ")"), true);
            }
        }
    }
}
