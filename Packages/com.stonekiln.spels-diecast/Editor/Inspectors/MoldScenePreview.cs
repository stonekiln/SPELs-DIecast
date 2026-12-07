using DIecast.Lifetimes.Lifecycle;
using DIecast.Prefabs.Molds;
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DIecast.Editor.Inspectors
{
    // Prefab モードの Scene ビューへ、IViewBindable の描画結果を反映する。
    // 元の Prefab には書き込まず、同じ階層の兄弟に保存されない複製を置き、元は Scene ビュー上でだけ隠す。
    // Inspector を閉じても Scene の表示を保てるよう、状態は Inspector ではなくここで持つ。
    static class MoldScenePreview
    {
        static GameObject clone;
        static GameObject original;
        static bool originalWasHidden;
        static MonoBehaviour previewedSource;
        static bool subscribed;

        internal static bool IsPreviewing(MonoBehaviour component) => clone && previewedSource == component;

        internal static void Open(MoldMetadata metadata, int index)
        {
            Close();
            Subscribe();
            MoldViewInputs row = metadata.ViewInputs[index];
            GameObject source = metadata.gameObject;
            Transform parent = source.transform.parent;

            // 元の Prefab ステージの中に置くが、HideAndDontSave なので Prefab には保存されない。
            // 親を揃えるのは、Prefab モードが用意する UI の Canvas の下で、元と同じ見た目にするため。
            MoldMetadata copy = Object.Instantiate(metadata, parent);
            if (!parent) SceneManager.MoveGameObjectToScene(copy.gameObject, source.scene);
            foreach (Transform item in copy.GetComponentsInChildren<Transform>(true))
                item.gameObject.hideFlags = HideFlags.HideAndDontSave;
            copy.gameObject.name = source.name + " (Preview)";

            try
            {
                MoldViewInputs copied = copy.ViewInputs[index];
                ViewPreviewRunner.Run(copied.Owner, copied.Inputs.Select(input => input.Slot.Value).ToArray());
                Canvas.ForceUpdateCanvases();
            }
            catch
            {
                Object.DestroyImmediate(copy.gameObject);
                throw;
            }

            clone = copy.gameObject;
            original = source;
            previewedSource = row.Owner;
            originalWasHidden = SceneVisibilityManager.instance.IsHidden(source, true);
            if (!originalWasHidden) SceneVisibilityManager.instance.Hide(source, true);
            SceneView.RepaintAll();
        }

        internal static void Close()
        {
            if (clone) Object.DestroyImmediate(clone);
            if (original && !originalWasHidden) SceneVisibilityManager.instance.Show(original, true);
            clone = null;
            original = null;
            previewedSource = null;
            originalWasHidden = false;
            SceneView.RepaintAll();
        }

        static void Subscribe()
        {
            if (subscribed) return;
            subscribed = true;
            // 保存・ステージの終了・再生・コンパイルのどれでも、複製を残さず元の表示に戻す。
            PrefabStage.prefabSaving += _ => Close();
            PrefabStage.prefabStageClosing += _ => Close();
            EditorApplication.playModeStateChanged += _ => Close();
            AssemblyReloadEvents.beforeAssemblyReload += Close;
        }
    }
}
