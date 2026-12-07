using DIecast.Prefabs.Molds;
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DIecast.Editor.Inspectors
{
    // Mold のルートで、この Mold(DI スコープ)に含まれる IViewBindable の入力を一覧し、プレビュー表示を切り替える。
    // 一覧の範囲は MoldMetadata が持つ部品の範囲で、DI 全体のルートから見た一覧ではない。
    sealed class MoldViewInputsPanel
    {
        readonly MoldMetadata metadata;
        // 部品ごとの表示・非表示。開閉の状態は Inspector が持つ（キー, 表示名, 初期状態 → 開いているか）。
        readonly Func<string, string, bool, bool> foldout;
        string openError;

        internal MoldViewInputsPanel(MoldMetadata metadata, Func<string, string, bool, bool> foldout)
        {
            this.metadata = metadata;
            this.foldout = foldout;
        }

        internal void Draw()
        {
            bool canPreview = CanPreview();
            bool isPreviewing = MoldScenePreview.IsPreviewing(metadata);
            if (!canPreview)
                EditorGUILayout.HelpBox("Edit Mode で Mold を Prefab モードで開くと、プレビューを切り替えられます。", MessageType.Info);

            // プレビューは切り替えだけをユーザーが行う。入力や元の Prefab を変えたときの描き直しは自動で行う。
            using (new EditorGUI.DisabledScope(!canPreview))
            {
                string caption = isPreviewing ? "プレビュー表示: オン（押すと元の見た目に戻す）" : "プレビュー表示: オフ（押すと入力を反映した見た目にする）";
                bool wantPreview = GUILayout.Toggle(isPreviewing, caption, "Button");
                if (wantPreview != isPreviewing)
                {
                    SwitchPreview(wantPreview);
                    GUIUtility.ExitGUI();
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

        void SwitchPreview(bool on)
        {
            openError = null;
            if (!on)
            {
                MoldScenePreview.Close();
                return;
            }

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
            if (canPreview)
                EditorGUILayout.HelpBox("Scene ビューに反映中です。入力や元の Prefab を変えると自動で描き直します。入力が空（None・初期値）の部品は何も変えません。オフにするか、Prefab の保存、モードの終了で元の表示に戻ります。", MessageType.None);
        }

        void DrawRows(bool isPreviewing)
        {
            using var serialized = new SerializedObject(metadata);
            using var rows = serialized.FindProperty("viewInputs");
            for (int index = 0; index < metadata.ViewInputs.Count; index++)
            {
                DrawRow(index, metadata.ViewInputs[index], rows);
            }

            // 入力を変えたら、元の変更通知を待たずに複製の確認を依頼する。
            if (serialized.ApplyModifiedProperties() && isPreviewing) MoldScenePreview.Refresh();
        }

        void DrawRow(int index, MoldViewInputs row, SerializedProperty rows)
        {
            string title = row.Owner ? row.Owner.GetType().Name + "  (" + row.Owner.gameObject.name + ")" : "Missing";
            if (!foldout("viewInputs.row." + index, title, true)) return;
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
