using DIecast.Prefabs.Molds;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DIecast.Editor.Inspectors
{
    sealed class MoldViewPreviewDrawer : MoldMetadataInspector.IInterfaceDrawer
    {
        readonly MoldMetadata metadata;
        MonoBehaviour failedComponent;
        string error;

        internal MoldViewPreviewDrawer(MoldMetadata metadata)
        {
            this.metadata = metadata;
        }

        public void Draw(MonoBehaviour component, MoldMetadata.InterfaceInfo contract)
        {
            int index = FindInputs(component);
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            bool canPreview = !EditorApplication.isPlayingOrWillChangePlaymode
                && stage != null && stage.IsPartOfPrefabContents(metadata.gameObject)
                && stage.IsPartOfPrefabContents(component.gameObject);
            if (!canPreview)
                EditorGUILayout.HelpBox("Edit Mode で Mold を Prefab モードで開くと、入力の編集とプレビューができます。", MessageType.Info);
            if (index < 0)
            {
                EditorGUILayout.HelpBox("入力情報がありません。Mold を再生成してください。", MessageType.Warning);
                return;
            }

            MoldViewInputs row = metadata.ViewInputs[index];
            if (!string.IsNullOrEmpty(row.Error))
            {
                EditorGUILayout.HelpBox(row.Error, MessageType.Error);
                return;
            }
            using (new EditorGUI.DisabledScope(!canPreview))
            {
                bool editable = DrawInputs(index, row);
                if (editable && GUILayout.Button("プレビュー"))
                {
                    Open(component, index);
                    GUIUtility.ExitGUI();
                }
                if (MoldScenePreview.IsPreviewing(component) && GUILayout.Button("元に戻す"))
                {
                    Close();
                    GUIUtility.ExitGUI();
                }
            }
            if (failedComponent == component && error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            if (canPreview && MoldScenePreview.IsPreviewing(component))
                EditorGUILayout.HelpBox("Scene ビューに反映中です。元に戻す、Prefab の保存、モードの終了で元の表示に戻ります。", MessageType.None);
        }

        int FindInputs(MonoBehaviour component)
        {
            for (int index = 0; index < metadata.ViewInputs.Count; index++)
            {
                if (metadata.ViewInputs[index].Owner == component) return index;
            }
            return -1;
        }

        bool DrawInputs(int index, MoldViewInputs row)
        {
            bool editable = true;
            using var serialized = new SerializedObject(metadata);
            using var rows = serialized.FindProperty("viewInputs");
            using var binding = rows.GetArrayElementAtIndex(index);
            using var inputs = binding.FindPropertyRelative("inputs");
            for (int offset = 0; offset < row.Inputs.Count; offset++)
            {
                MoldViewInput input = row.Inputs[offset];
                using var descriptor = inputs.GetArrayElementAtIndex(offset);
                using var slot = descriptor.FindPropertyRelative("slot");
                using var field = slot.FindPropertyRelative("value");
                if (field == null)
                {
                    EditorGUILayout.HelpBox(input.Name + " の入力が見つかりません。Mold を再生成してください。", MessageType.Warning);
                    editable = false;
                    continue;
                }
                EditorGUILayout.PropertyField(field, new GUIContent(input.Name + " (" + input.TypeName + ")"), true);
            }
            if (serialized.ApplyModifiedProperties() && MoldScenePreview.IsPreviewing(row.Owner))
            {
                // 入力を変えたら、Scene の表示も新しい値で描き直す。
                Open(row.Owner, index);
                GUIUtility.ExitGUI();
            }
            return editable;
        }

        void Open(MonoBehaviour component, int index)
        {
            failedComponent = null;
            error = null;
            try { MoldScenePreview.Open(metadata, index); }
            catch (System.Exception exception) { Fail(component, exception); }
        }

        void Fail(MonoBehaviour component, System.Exception exception)
        {
            Close();
            failedComponent = component;
            error = "プレビューを表示できません。 " + exception.GetBaseException().Message;
        }

        static void Close() => MoldScenePreview.Close();

        // Scene の表示は Inspector を閉じても残すため、ここでは何も解除しない。
        public void Dispose() { }
    }
}
