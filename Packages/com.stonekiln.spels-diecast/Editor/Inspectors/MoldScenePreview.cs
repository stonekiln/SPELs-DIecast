using DIecast.Lifetimes.Lifecycle;
using DIecast.Prefabs.Molds;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DIecast.Editor.Inspectors
{
    // Prefab モードの Scene ビューへ、Mold(DI スコープ)内の全 IViewBindable の描画結果をまとめて反映する。
    // 元の Prefab には書き込まず、同じ階層の兄弟に保存されない複製を置き、元は Scene ビュー上でだけ隠す。
    // 元が隠れていても編集は続くので、元の変更を検出して複製を作り直し、Scene の表示が古いままにならないようにする。
    // Inspector を閉じても Scene の表示を保てるよう、状態は Inspector ではなくここで持つ。
    static class MoldScenePreview
    {
        // 入力欄のドラッグなどで変更が連続して届くため、止まってから確認する。
        const double SettleSeconds = 0.15;

        static MoldMetadata source;
        static GameObject clone;
        static string sourceSignature;
        static bool originalWasHidden;
        static bool checkRequested;
        static double lastChangeTime;
        static bool lifetimeSubscribed;
        static bool cloneVisibleInHierarchy;
        static readonly List<(string Component, string Message)> failures = new();

        /// <summary>複製を作った・作り直した・破棄したときに通知する。Inspector の再描画用。</summary>
        internal static event Action Changed;

        internal static GameObject Clone => clone;

        // 1つの部品の失敗で他の部品のプレビューまで止めないため、失敗は部品ごとに集めて表示する。
        internal static IReadOnlyList<(string Component, string Message)> Failures => failures;

        internal static bool IsPreviewing(MoldMetadata metadata) => clone && source == metadata;

        internal static bool IsCloneVisibleInHierarchy => cloneVisibleInHierarchy;

        /// <summary>
        /// 診断用。複製を Hierarchy にも表示する（既定は隠す）。Scene ビューに何も出ないとき、
        /// 複製が存在するか、HideInHierarchy の影響かを切り分けるために使う。
        /// </summary>
        internal static void SetCloneVisibleInHierarchy(bool visible)
        {
            cloneVisibleInHierarchy = visible;
            if (clone) ApplyHideFlags(clone);
            EditorApplication.DirtyHierarchyWindowSorting();
            NotifyChanged();
        }

        /// <summary>診断用。複製の所属シーン、有効状態、表示状態、描画物の数を1行で返す。</summary>
        internal static string Describe()
        {
            if (!clone) return "複製はありません。";
            var visibility = SceneVisibilityManager.instance;
            Renderer[] renderers = clone.GetComponentsInChildren<Renderer>(true);
            return $"{clone.name}: scene='{clone.scene.name}' (元 '{(source ? source.gameObject.scene.name : "?")}')、"
                + $"activeInHierarchy={clone.activeInHierarchy}、位置={clone.transform.position}、"
                + $"Renderer {renderers.Length} 個、SceneVisibility で非表示={visibility.IsHidden(clone, true)}、"
                + $"元が非表示={(source ? visibility.IsHidden(source.gameObject, true) : false)}";
        }

        internal static void Open(MoldMetadata metadata)
        {
            Close();
            SubscribeLifetime();
            var found = new List<(string Component, string Message)>();
            GameObject created = Build(metadata, found);

            source = metadata;
            clone = created;
            failures.AddRange(found);
            originalWasHidden = SceneVisibilityManager.instance.IsHidden(metadata.gameObject, true);
            if (!originalWasHidden) SceneVisibilityManager.instance.Hide(metadata.gameObject, true);
            sourceSignature = Signature(metadata.gameObject);

            ObjectChangeEvents.changesPublished += OnChangesPublished;
            Undo.undoRedoPerformed += RequestCheck;
            EditorApplication.update += Tick;
            NotifyChanged();
        }

        internal static void Close()
        {
            ObjectChangeEvents.changesPublished -= OnChangesPublished;
            Undo.undoRedoPerformed -= RequestCheck;
            EditorApplication.update -= Tick;
            if (clone) Object.DestroyImmediate(clone);
            if (source && !originalWasHidden) SceneVisibilityManager.instance.Show(source.gameObject, true);
            clone = null;
            source = null;
            sourceSignature = null;
            originalWasHidden = false;
            checkRequested = false;
            failures.Clear();
            NotifyChanged();
        }

        /// <summary>Inspector の入力を変えたときに、元の変更通知を待たず確認を依頼する。</summary>
        internal static void Refresh()
        {
            if (clone) RequestCheck();
        }

        /// <summary>
        /// 元の内容が前回の複製から変わっていれば複製を作り直す。変わっていなければ何もしない。
        /// 変更通知の種類は見ず、元の階層のシリアライズ内容の比較で判断する。複製自身の更新や
        /// 元の表示切り替えが通知を起こしても、元の内容が同じなら作り直しは起きず、ループしない。
        /// </summary>
        internal static bool RebuildIfSourceChanged()
        {
            if (!clone || !source) return false;
            string current = Signature(source.gameObject);
            if (current == sourceSignature) return false;
            sourceSignature = current;

            var found = new List<(string Component, string Message)>();
            GameObject created = null;
            try
            {
                created = Build(source, found);
            }
            catch (Exception exception)
            {
                // 作り直せないときは、直前の複製を残して理由を表示する。
                found.Clear();
                found.Add(("プレビュー", exception.GetBaseException().Message));
            }

            if (created)
            {
                Object.DestroyImmediate(clone);
                clone = created;
            }
            failures.Clear();
            failures.AddRange(found);
            NotifyChanged();
            return true;
        }

        static GameObject Build(MoldMetadata metadata, List<(string Component, string Message)> found)
        {
            GameObject original = metadata.gameObject;
            Transform parent = original.transform.parent;

            // 元の Prefab ステージの中に置くが、HideAndDontSave なので Prefab には保存されない。
            // 親を揃えるのは、Prefab モードが用意する UI の Canvas の下で、元と同じ見た目にするため。
            MoldMetadata copy = Object.Instantiate(metadata, parent);
            if (!parent) SceneManager.MoveGameObjectToScene(copy.gameObject, original.scene);
            ApplyHideFlags(copy.gameObject);
            copy.gameObject.name = original.name + " (Preview)";

            try
            {
                foreach (MoldViewInputs row in copy.ViewInputs) ApplyRow(row, found);
                Canvas.ForceUpdateCanvases();
            }
            catch
            {
                Object.DestroyImmediate(copy.gameObject);
                throw;
            }
            return copy.gameObject;
        }

        static void ApplyHideFlags(GameObject root)
        {
            // 既定は HideAndDontSave（Hierarchy にも Inspector にも出さず、保存もしない）。
            // 診断で Hierarchy に出すときも、保存はしない。
            HideFlags flags = cloneVisibleInHierarchy ? HideFlags.DontSaveInEditor | HideFlags.NotEditable : HideFlags.HideAndDontSave;
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
                item.gameObject.hideFlags = flags;
        }

        static void ApplyRow(MoldViewInputs row, List<(string Component, string Message)> found)
        {
            if (!row.Owner) return;
            string label = row.Owner.GetType().Name + " (" + row.Owner.gameObject.name + ")";
            if (!string.IsNullOrEmpty(row.Error))
            {
                found.Add((label, row.Error));
                return;
            }

            try
            {
                ViewPreviewRunner.Run(row.Owner, row.Inputs.Select(input => input.Slot.Value).ToArray());
            }
            catch (Exception exception)
            {
                found.Add((label, exception.GetBaseException().Message));
            }
        }

        // 部品の追加・削除、名前、有効状態、各部品のシリアライズ内容までを1つの文字列にして比べる。
        static string Signature(GameObject root)
        {
            var text = new StringBuilder();
            foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
            {
                GameObject item = node.gameObject;
                text.Append(item.name).Append('|').Append(item.activeSelf).Append('|').Append(item.layer).Append('\n');
                foreach (Component component in item.GetComponents<Component>())
                    text.Append(component ? EditorJsonUtility.ToJson(component) : "<missing>").Append('\n');
            }
            return text.ToString();
        }

        static void OnChangesPublished(ref ObjectChangeEventStream stream) => RequestCheck();

        static void RequestCheck()
        {
            checkRequested = true;
            lastChangeTime = EditorApplication.timeSinceStartup;
        }

        static void Tick()
        {
            if (!clone || !source)
            {
                // 元の Prefab ステージが閉じられるなどで元が消えたときは、複製だけを残さない。
                Close();
                return;
            }
            if (!checkRequested || EditorApplication.timeSinceStartup - lastChangeTime < SettleSeconds) return;
            checkRequested = false;
            RebuildIfSourceChanged();
        }

        static void NotifyChanged()
        {
            Changed?.Invoke();
            SceneView.RepaintAll();
        }

        static void SubscribeLifetime()
        {
            if (lifetimeSubscribed) return;
            lifetimeSubscribed = true;
            // 保存・ステージの終了・再生・コンパイルのどれでも、複製を残さず元の表示に戻す。
            PrefabStage.prefabSaving += _ => Close();
            PrefabStage.prefabStageClosing += _ => Close();
            EditorApplication.playModeStateChanged += _ => Close();
            AssemblyReloadEvents.beforeAssemblyReload += Close;
        }
    }
}
