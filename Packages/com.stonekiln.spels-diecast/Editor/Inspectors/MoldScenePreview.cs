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
    // Prefab モードと、シーンに置いた Mold の Scene ビューへ、Mold(DI スコープ)内の全 IViewBindable の描画結果をまとめて反映する。
    // 元には書き込まず、同じ階層の兄弟に保存されない複製を置き、元は Scene ビュー上でだけ隠す。
    // 元が隠れていても編集は続くので、元の変更を検出して複製を作り直し、Scene の表示が古いままにならないようにする。
    // シーンには複数の Mold を置けるので、複製は Mold ごとの状態で持ち、同時に複数を出せる。
    // Inspector を閉じても Scene の表示を保てるよう、状態は Inspector ではなくここで持つ。
    static class MoldScenePreview
    {
        // 入力欄のドラッグなどで変更が連続して届くため、止まってから確認する。
        const double SettleSeconds = 0.15;

        // 1つの Mold の複製の状態。複製が null でもエントリがある間は、プレビューがオンのままであることを表す（保存の間など）。
        sealed class Entry
        {
            internal MoldMetadata Source;
            // 元が消えた後も、どのシーンの複製かを判断できるよう作成時に控える。
            internal Scene SourceScene;
            internal GameObject Clone;
            internal string SourceSignature;
            internal bool OriginalWasHidden;
            internal bool OriginalHiddenByPreview;
            internal readonly List<(string Component, string Message)> Failures = new();
        }

        static readonly List<Entry> entries = new();
        static bool checkRequested;
        static double lastChangeTime;
        static bool lifetimeSubscribed;
        static bool updateSubscribed;

        /// <summary>複製を作った・作り直した・破棄したときに通知する。Inspector の再描画用。</summary>
        internal static event Action Changed;

        internal static int PreviewCount => entries.Count;

        internal static GameObject CloneOf(MoldMetadata metadata) => Find(metadata)?.Clone;

        // 1つの部品の失敗で他の部品のプレビューまで止めないため、失敗は部品ごとに集めて表示する。
        internal static IReadOnlyList<(string Component, string Message)> FailuresOf(MoldMetadata metadata)
            => (IReadOnlyList<(string Component, string Message)>)Find(metadata)?.Failures
                ?? Array.Empty<(string Component, string Message)>();

        internal static bool IsPreviewing(MoldMetadata metadata) => Find(metadata) != null;

        /// <summary>
        /// Edit Mode で、Prefab モードで開いた Mold、またはシーンに置いた Mold（Prefab インスタンスのルート）なら true。
        /// シーンの保存データを保持する MoldMetadata（Prefab ではない）や、Prefab モードの外の Prefab アセットは対象外。
        /// </summary>
        internal static bool CanPreview(MoldMetadata metadata)
        {
            if (!metadata || EditorApplication.isPlayingOrWillChangePlaymode) return false;
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null) return stage.IsPartOfPrefabContents(metadata.gameObject);
            return IsPlacedInScene(metadata);
        }

        internal static bool IsPlacedInScene(MoldMetadata metadata)
        {
            if (!metadata || EditorUtility.IsPersistent(metadata)) return false;
            GameObject instance = metadata.gameObject;
            return instance.scene.IsValid() && instance.scene.isLoaded
                && (instance.hideFlags & (HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild)) == 0
                && PrefabUtility.IsAnyPrefabInstanceRoot(instance);
        }

        /// <summary>開いているシーンに置いた Mold すべてにプレビューを重ねる。出せなかった Mold は失敗の一覧に入れる。</summary>
        internal static int OpenAllPlaced(List<string> errors)
        {
            int opened = 0;
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                Scene scene = SceneManager.GetSceneAt(index);
                if (!scene.isLoaded) continue;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (MoldMetadata metadata in root.GetComponentsInChildren<MoldMetadata>(false))
                    {
                        if (!IsPlacedInScene(metadata) || IsPreviewing(metadata) || !metadata.IsBaked) continue;
                        try
                        {
                            Open(metadata);
                            opened++;
                        }
                        catch (Exception exception)
                        {
                            errors?.Add(metadata.name + ": " + exception.GetBaseException().Message);
                        }
                    }
                }
            }
            return opened;
        }

        static Entry Find(MoldMetadata metadata)
            => metadata ? entries.Find(entry => entry.Source == metadata) : null;

        internal static void Open(MoldMetadata metadata)
        {
            Close(metadata);
            var found = new List<(string Component, string Message)>();
            GameObject created = Build(metadata, found);

            var entry = new Entry
            {
                Source = metadata,
                SourceScene = metadata.gameObject.scene,
                Clone = created,
            };
            entry.Failures.AddRange(found);
            HideOriginal(entry);
            entry.SourceSignature = Signature(metadata.gameObject);
            entries.Add(entry);

            Subscribe();
            NotifyChanged();
        }

        internal static void Close(MoldMetadata metadata)
        {
            Entry entry = Find(metadata);
            if (entry == null) return;
            Remove(entry);
            NotifyChanged();
        }

        internal static void CloseAll()
        {
            if (entries.Count == 0) return;
            foreach (Entry entry in entries.ToArray()) Remove(entry);
            NotifyChanged();
        }

        // 保存先のシーンや Prefab ステージが閉じるときに、そこにある Mold のプレビューだけを閉じる。
        internal static void CloseIn(Scene scene)
        {
            Entry[] targets = entries.Where(entry => entry.SourceScene == scene).ToArray();
            if (targets.Length == 0) return;
            foreach (Entry entry in targets) Remove(entry);
            NotifyChanged();
        }

        static void Remove(Entry entry)
        {
            entries.Remove(entry);
            if (entry.Clone) Object.DestroyImmediate(entry.Clone);
            entry.Clone = null;
            ShowOriginal(entry);
            if (entries.Count == 0) Unsubscribe();
        }

        static void HideOriginal(Entry entry)
        {
            entry.OriginalWasHidden = SceneVisibilityManager.instance.IsHidden(entry.Source.gameObject, true);
            if (entry.OriginalWasHidden) return;
            SceneVisibilityManager.instance.Hide(entry.Source.gameObject, true);
            entry.OriginalHiddenByPreview = true;
        }

        static void ShowOriginal(Entry entry)
        {
            if (!entry.OriginalHiddenByPreview || !entry.Source) return;
            SceneVisibilityManager.instance.Show(entry.Source.gameObject, true);
            entry.OriginalHiddenByPreview = false;
        }

        /// <summary>Inspector の入力を変えたときに、元の変更通知を待たず確認を依頼する。</summary>
        internal static void Refresh()
        {
            if (entries.Count != 0) RequestCheck();
        }

        /// <summary>
        /// Prefab やシーンの保存（Auto Save を含む）の間だけ複製を取り除く。保存される階層に複製を混ぜないためで、
        /// プレビューはオンのままにし、保存の後の次の更新で複製を作り直す。入力を変えるたびに Auto Save が
        /// 走っても、プレビューが切れないようにするため。元を隠した表示状態も、保存の間だけ元に戻す。
        /// </summary>
        internal static void SuspendForSave() => Suspend(_ => true);

        internal static void SuspendForSave(Scene scene) => Suspend(entry => entry.SourceScene == scene);

        static void Suspend(Func<Entry, bool> target)
        {
            bool changed = false;
            foreach (Entry entry in entries.Where(entry => entry.Clone && target(entry)))
            {
                Object.DestroyImmediate(entry.Clone);
                entry.Clone = null;
                ShowOriginal(entry);
                changed = true;
            }
            if (changed) NotifyChanged();
        }

        /// <summary>
        /// 元の内容が前回の複製から変わっていれば複製を作り直す。変わっていなければ何もしない。
        /// 変更通知の種類は見ず、元の階層のシリアライズ内容の比較で判断する。複製自身の更新や
        /// 元の表示切り替えが通知を起こしても、元の内容が同じなら作り直しは起きず、ループしない。
        /// 1つでも作り直したら true。
        /// </summary>
        internal static bool RebuildIfSourceChanged()
        {
            bool rebuilt = false;
            foreach (Entry entry in entries.ToArray())
            {
                if (entry.Clone && entry.Source) rebuilt |= RebuildIfChanged(entry);
            }
            if (rebuilt) NotifyChanged();
            return rebuilt;
        }

        static bool RebuildIfChanged(Entry entry)
        {
            string current = Signature(entry.Source.gameObject);
            if (current == entry.SourceSignature) return false;
            entry.SourceSignature = current;

            var found = new List<(string Component, string Message)>();
            GameObject created = null;
            try
            {
                created = Build(entry.Source, found);
            }
            catch (Exception exception)
            {
                // 作り直せないときは、直前の複製を残して理由を表示する。
                found.Clear();
                found.Add(("Preview", exception.GetBaseException().Message));
            }

            if (created)
            {
                Object.DestroyImmediate(entry.Clone);
                entry.Clone = created;
            }
            entry.Failures.Clear();
            entry.Failures.AddRange(found);
            return true;
        }

        static GameObject Build(MoldMetadata metadata, List<(string Component, string Message)> found)
        {
            GameObject original = metadata.gameObject;
            Transform parent = original.transform.parent;

            // 元と同じ場所に置くが、HideAndDontSave なので Prefab にもシーンにも保存されない。
            // Baker も DontSave の階層を Root の部品・置いた Mold の一覧から外す。
            // 親を揃えるのは、Prefab モードが用意する UI の Canvas の下で、元と同じ見た目にするため。
            MoldMetadata copy = Object.Instantiate(metadata, parent);
            if (!parent) SceneManager.MoveGameObjectToScene(copy.gameObject, original.scene);
            foreach (Transform item in copy.GetComponentsInChildren<Transform>(true))
                item.gameObject.hideFlags = HideFlags.HideAndDontSave;
            copy.gameObject.name = original.name + " (Preview)";

            try
            {
                IReadOnlyDictionary<Type, object> arguments = ArgumentsOf(copy);
                foreach (MoldViewInputs row in copy.ViewInputs) ApplyRow(row, arguments, found);
                Canvas.ForceUpdateCanvases();
            }
            catch
            {
                Object.DestroyImmediate(copy.gameObject);
                throw;
            }
            return copy.gameObject;
        }

        // 置いた Mold に入力済みの引数。実行時に Mold のスコープへ渡す値と同じなので、source が引数だけで決まる部品は実際の見た目になる。
        // 未入力のスロットは渡さない（その型を要求する部品は、表示入力で描く側に回る）。
        internal static IReadOnlyDictionary<Type, object> ArgumentsOf(MoldMetadata metadata)
        {
            var arguments = new Dictionary<Type, object>();
            foreach (MoldArgumentSlot slot in metadata.ArgumentSlots)
            {
                if (slot == null || !slot.IsAssigned) continue;
                Type type = Type.GetType(slot.TypeId, false);
                if (type != null) arguments[type] = slot.Value;
            }
            return arguments;
        }

        static void ApplyRow(MoldViewInputs row, IReadOnlyDictionary<Type, object> arguments, List<(string Component, string Message)> found)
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
                // 引数だけで依存が解決できる部品は、実行時と同じ source で描く。引数以外の依存（イベントや他のサービス）を
                // 要求する部品は、ここでは描かず、下の表示入力で描く。
                if (arguments.Count != 0 && ViewPreviewRunner.TryRunFromArguments(row.Owner, arguments)) return;

                // 入力が何も入っていない（None・初期値のまま）部品は、プレビューで何もせず元の表示のままにする。
                // 初期値を update に渡して表示を空にしてしまうと、入力する前の Prefab の見た目が分からなくなるため。
                if (IsInitial(row)) return;
                ViewPreviewRunner.Run(row.Owner, row.Inputs.Select(input => input.Slot.Value).ToArray());
            }
            catch (Exception exception)
            {
                found.Add((label, exception.GetBaseException().Message));
            }
        }

        // 入力ごとに、新しく作った空の入力欄と JSON を比べる。型ごとの「初期値」の判定を自前で持たず、
        // 保存される形そのもの（null と空文字、空の配列なども同じ扱い）で比べるため。
        static bool IsInitial(MoldViewInputs row)
        {
            foreach (MoldViewInput input in row.Inputs)
            {
                if (input.Slot == null) continue;
                object fresh = Activator.CreateInstance(input.Slot.GetType(), nonPublic: true);
                if (JsonUtility.ToJson(input.Slot) != JsonUtility.ToJson(fresh)) return false;
            }
            return true;
        }

        // 部品の追加・削除、名前、有効状態、各部品のシリアライズ内容までを1つの文字列にして比べる。
        // 置いた Mold の引数スロットも MoldMetadata の内容なので、引数の変更でも作り直される。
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

        // 保存で取り除いた複製を作り直す。元の内容は保存の間に変わらないので、署名も取り直す。
        static void Resume(Entry entry)
        {
            var found = new List<(string Component, string Message)>();
            try
            {
                entry.Clone = Build(entry.Source, found);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Remove(entry);
                return;
            }
            HideOriginal(entry);
            entry.SourceSignature = Signature(entry.Source.gameObject);
            entry.Failures.Clear();
            entry.Failures.AddRange(found);
        }

        internal static void Tick()
        {
            if (entries.Count == 0) return;
            bool changed = false;
            foreach (Entry entry in entries.ToArray())
            {
                if (!entry.Source)
                {
                    // 元の Prefab ステージが閉じられる、シーンから消えるなどで元が無くなったときは、複製だけを残さない。
                    Remove(entry);
                    changed = true;
                }
                else if (!entry.Clone)
                {
                    Resume(entry);
                    changed = true;
                }
            }
            if (changed) NotifyChanged();
            if (!checkRequested || EditorApplication.timeSinceStartup - lastChangeTime < SettleSeconds) return;
            checkRequested = false;
            RebuildIfSourceChanged();
        }

        static void NotifyChanged()
        {
            Changed?.Invoke();
            SceneView.RepaintAll();
        }

        static void Subscribe()
        {
            SubscribeLifetime();
            if (updateSubscribed) return;
            updateSubscribed = true;
            ObjectChangeEvents.changesPublished += OnChangesPublished;
            Undo.undoRedoPerformed += RequestCheck;
            EditorApplication.update += Tick;
        }

        static void Unsubscribe()
        {
            updateSubscribed = false;
            checkRequested = false;
            ObjectChangeEvents.changesPublished -= OnChangesPublished;
            Undo.undoRedoPerformed -= RequestCheck;
            EditorApplication.update -= Tick;
        }

        // 保存の間は複製を取り除いて保存後に作り直す。シーン・ステージの終了では、そこの複製を残さず元の表示に戻す。
        // 再生・コンパイルの前は、複製を持ち越さないよう全部破棄する（Baker は DontSave を除外するが、念のため）。
        internal static void HandlePlayModeStateChanged(PlayModeStateChange state) => CloseAll();

        static void SubscribeLifetime()
        {
            if (lifetimeSubscribed) return;
            lifetimeSubscribed = true;
            PrefabStage.prefabSaving += root => SuspendForSave(root.scene);
            PrefabStage.prefabStageClosing += stage => CloseIn(stage.scene);
            EditorSceneManager.sceneSaving += (scene, _) => SuspendForSave(scene);
            EditorSceneManager.sceneClosing += (scene, _) => CloseIn(scene);
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload += CloseAll;
        }
    }
}
