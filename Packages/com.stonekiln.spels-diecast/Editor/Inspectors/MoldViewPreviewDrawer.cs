using DIecast.Prefabs.Molds;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DIecast.Editor.Inspectors
{
    sealed class MoldViewPreviewDrawer : MoldMetadataInspector.IInterfaceDrawer
    {
        readonly MoldMetadata metadata;
        MoldPrefabPreview preview;
        MonoBehaviour previewedComponent;
        MonoBehaviour failedComponent;
        string error;

        internal MoldViewPreviewDrawer(MoldMetadata metadata)
        {
            this.metadata = metadata;
            PrefabStage.prefabSaving += OnSaving;
            PrefabStage.prefabStageClosing += OnClosing;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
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
                if (previewedComponent == component && GUILayout.Button("元に戻す"))
                {
                    Close();
                    GUIUtility.ExitGUI();
                }
            }
            if (failedComponent == component && error != null) EditorGUILayout.HelpBox(error, MessageType.Error);
            if (canPreview && previewedComponent == component && preview != null)
            {
                Rect area = GUILayoutUtility.GetRect(32f, 180f, GUILayout.ExpandWidth(true));
                try { preview.Draw(area); }
                catch (System.Exception exception) { Fail(component, exception); }
            }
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
            if (serialized.ApplyModifiedProperties() && previewedComponent == row.Owner)
            {
                Close();
                GUIUtility.ExitGUI();
            }
            return editable;
        }

        void Open(MonoBehaviour component, int index)
        {
            Close();
            failedComponent = null;
            error = null;
            try
            {
                preview = new MoldPrefabPreview(metadata, index);
                previewedComponent = component;
            }
            catch (System.Exception exception) { Fail(component, exception); }
        }

        void Fail(MonoBehaviour component, System.Exception exception)
        {
            Close();
            failedComponent = component;
            error = "プレビューを表示できません。 " + exception.GetBaseException().Message;
        }

        void OnSaving(GameObject root) => Close();
        void OnClosing(PrefabStage stage) => Close();
        void OnPlayModeChanged(PlayModeStateChange state) => Close();

        void Close()
        {
            preview?.Dispose();
            preview = null;
            previewedComponent = null;
        }

        public void Dispose()
        {
            PrefabStage.prefabSaving -= OnSaving;
            PrefabStage.prefabStageClosing -= OnClosing;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            Close();
        }
    }
}
