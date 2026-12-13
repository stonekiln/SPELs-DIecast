using DIecast.Prefabs.Molds;
using System;
using UnityEditor;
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
                EditorGUILayout.HelpBox("In Edit Mode, select a Mold opened in Prefab Mode or a Mold placed in a scene to toggle the preview.", MessageType.Info);

            // プレビューは切り替えだけをユーザーが行う。入力や元の Prefab を変えたときの描き直しは自動で行う。
            using (new EditorGUI.DisabledScope(!canPreview))
            {
                string caption = isPreviewing ? "Preview: On (click to restore the original look)" : "Preview: Off (click to show the look with the inputs applied)";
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

        bool CanPreview() => MoldScenePreview.CanPreview(metadata);

        void SwitchPreview(bool on)
        {
            openError = null;
            if (!on)
            {
                MoldScenePreview.Close(metadata);
                return;
            }

            try
            {
                MoldScenePreview.Open(metadata);
            }
            catch (Exception exception)
            {
                openError = "The preview cannot be shown. " + exception.GetBaseException().Message;
            }
        }

        void DrawStatus(bool canPreview, bool isPreviewing)
        {
            if (openError != null) EditorGUILayout.HelpBox(openError, MessageType.Error);
            if (!isPreviewing) return;

            // 1つの部品が失敗しても残りは反映済み。どの部品が失敗したかを部品ごとに示す。
            foreach (var failure in MoldScenePreview.FailuresOf(metadata))
                EditorGUILayout.HelpBox(failure.Component + ": " + failure.Message, MessageType.Error);
            if (canPreview)
                EditorGUILayout.HelpBox("Showing in the Scene view. It is redrawn automatically when the inputs or the original change. On a placed Mold, components that can be drawn from the arguments alone use the argument values, and the other components use their view inputs. Components whose inputs are empty (None or the default) are left unchanged. The original look returns when you turn the preview off, enter Play Mode, or leave the scene or Prefab Mode (it is detached temporarily while saving).", MessageType.None);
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
                    EditorGUILayout.HelpBox("The input " + input.Name + " was not found. Rebuild the Mold.", MessageType.Warning);
                    return;
                }
                EditorGUILayout.PropertyField(field, new GUIContent(input.Name + " (" + input.TypeName + ")"), true);
            }
        }
    }
}
