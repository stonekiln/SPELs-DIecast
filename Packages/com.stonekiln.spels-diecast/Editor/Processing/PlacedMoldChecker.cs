#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を、中身として使う。
using DIecast.Prefabs.Molds;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DIecast.Editor.Processing
{
    // Play・ビルドの検査（MoldBaker）が必ず止める置き方を、置いた時点で Console に出す。
    // 検査を Baker に任せたままだと、置いてから Play を押すまで気づけない。
    // 対象は「シリアライズできない型の引数を持つ Mold を置いた」場合（引数の宣言が読めない場合も同じ理由で止まるので含む）。
    // 未入力の引数などは、置いた直後は入力の途中なので対象にしない。
    [InitializeOnLoad]
    static class PlacedMoldChecker
    {
        // 階層の変更は連続して届くので、止まってから確認する。
        const double SettleSeconds = 0.3;

        // 報告済みの置いた Mold と理由。同じ内容を変更のたびに繰り返さず、直ったら忘れて、再発したらもう一度出す。
        static readonly Dictionary<GameObject, string> reported = new();
        static bool requested;
        static double lastRequest;

        static PlacedMoldChecker()
        {
            ObjectChangeEvents.changesPublished += OnChangesPublished;
            Undo.undoRedoPerformed += Request;
            EditorSceneManager.sceneOpened += (_, _) => Request();
            EditorApplication.update += Tick;
            // コンパイル後（ドメイン再読み込み後）は、開いたままのシーンも確認する。
            Request();
        }

        static void OnChangesPublished(ref ObjectChangeEventStream stream) => Request();

        static void Request()
        {
            requested = true;
            lastRequest = EditorApplication.timeSinceStartup;
        }

        static void Tick()
        {
            if (!requested || EditorApplication.timeSinceStartup - lastRequest < SettleSeconds) return;
            // 再生中・コンパイル中・事前生成中は確認を持ち越す（再生を終えたあとに確認される）。
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || MoldBaker.Baking) return;
            requested = false;
            Check();
        }

        /// <summary>開いているシーンの置いた Mold を確認し、問題のある Mold の数を返す。新しく見つかった問題だけ Console に出す。</summary>
        internal static int Check()
        {
            var current = new Dictionary<GameObject, string>();
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                Scene scene = SceneManager.GetSceneAt(index);
                if (!scene.isLoaded) continue;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (MoldMetadata metadata in root.GetComponentsInChildren<MoldMetadata>(true))
                        Inspect(scene, metadata, current);
                }
            }
            reported.Clear();
            foreach (KeyValuePair<GameObject, string> item in current) reported.Add(item.Key, item.Value);
            return current.Count;
        }

        static void Inspect(Scene scene, MoldMetadata metadata, Dictionary<GameObject, string> current)
        {
            GameObject instance = metadata.gameObject;
            // プレビューの複製（HideAndDontSave）は保存も Bake もされないので、置いた Mold ではない。
            if ((instance.hideFlags & (HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild)) != 0) return;
            if (!MoldBaker.IsPlacedMold(instance)) return;

            string reason = MoldArgumentBaker.DiagnoseRuntimeOnly(metadata, out bool _);
            if (reason == null) return;

            string message = scene.name + " / " + instance.name + ": " + reason;
            current[instance] = message;
            if (!reported.TryGetValue(instance, out string previous) || previous != message)
                Debug.LogError(message, instance);
        }
    }
}
