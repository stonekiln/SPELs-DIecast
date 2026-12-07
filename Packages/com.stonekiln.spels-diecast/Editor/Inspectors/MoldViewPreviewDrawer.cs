using DIecast.Prefabs.Molds;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DIecast.Editor.Inspectors
{
    // 部品ツリーの IViewBindable の行。入力の編集とプレビューは Mold ルートの「表示入力」にまとめたので、
    // ここは、この部品がどの入力を受け取るかを示すだけにする（同じ値を2か所で編集しないため）。
    sealed class MoldViewPreviewDrawer : MoldMetadataInspector.IInterfaceDrawer
    {
        readonly MoldMetadata metadata;

        internal MoldViewPreviewDrawer(MoldMetadata metadata)
        {
            this.metadata = metadata;
        }

        public void Draw(MonoBehaviour component, MoldMetadata.InterfaceInfo contract)
        {
            MoldViewInputs row = metadata.ViewInputs.FirstOrDefault(candidate => candidate.Owner == component);
            if (row == null)
            {
                EditorGUILayout.HelpBox("入力情報がありません。Mold を再生成してください。", MessageType.Warning);
                return;
            }
            if (!string.IsNullOrEmpty(row.Error))
            {
                EditorGUILayout.HelpBox(row.Error, MessageType.Error);
                return;
            }

            string names = string.Join(", ", row.Inputs.Select(input => input.Name + " (" + input.TypeName + ")"));
            EditorGUILayout.LabelField("入力", names, EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("編集とプレビューは「表示入力」で行います。", EditorStyles.miniLabel);
        }

        public void Dispose() { }
    }
}
