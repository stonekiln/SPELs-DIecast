using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.UI;

namespace Layer1Perf.J
{
    /// <summary>
    /// 先行「先-7」: J（所有の統合）の費用分解。Unity の API を、SPELs を通さずに1回ずつ測る。
    /// op: newgo / newgo-rect / addcomp / addcomp-image / setactive-on / setactive-off / setactive-noop / setparent / setparent-noop / destroy / instantiate
    ///     idle-none / idle-active / idle-inactive / idle-active-layout / idle-inactive-layout（待機個体の1フレームの費用）。
    /// サンプルは 1 呼び出し 1 点。「呼出し総数」と「何も変えない呼び出し（no-op）」は別の op として分けて測る。
    /// </summary>
    public sealed class JCostRunner : MonoBehaviour
    {
        IEnumerator Start()
        {
            if (Layer1Run.Arg("out") == null) yield break;
            string op = Layer1Run.Arg("jop", "newgo");
            int n = Layer1Run.IntArg("n", 1000);
            int warmup = Layer1Run.IntArg("warmup", 20);
            int frames = Layer1Run.IntArg("frames", 60);
            // 待機の測定は、垂直同期が上限にならないように切る。操作の測定にも同じ設定を使う（比較をそろえる）。
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            bool idle = op.StartsWith("idle", StringComparison.Ordinal);
            if (idle) { warmup = Math.Max(warmup, 60); frames = Math.Max(frames, 240); }
            var canvasObject = new GameObject("J Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var parentA = new GameObject("A", typeof(RectTransform)).GetComponent<RectTransform>();
            var parentB = new GameObject("B", typeof(RectTransform)).GetComponent<RectTransform>();
            parentA.SetParent(canvasObject.transform, false);
            parentB.SetParent(canvasObject.transform, false);
            var template = new GameObject("Template", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(JProbe));
            template.SetActive(false);
            template.transform.SetParent(parentA, false);
            templateInstance = template;
            using (var run = new Layer1Run(checked(n * frames)))
            {
                var objects = new GameObject[n];
                var transforms = new Transform[n];
                bool first = true;
                int created = 0;
                try
                {
                    if (idle) CreateIdle(op, n, parentA, objects, run, ref first, ref created);
                    for (int frame = 0; frame < warmup + frames; frame++)
                    {
                        bool measured = frame >= warmup;
                        if (!idle) created = Cycle(op, n, parentA, parentB, objects, transforms, run, measured, ref first);
                        yield return null;
                        run.Frame(Time.unscaledDeltaTime, measured);
                    }
                }
                finally
                {
                    for (int i = 0; i < n; i++) if (objects[i]) Destroy(objects[i]);
                }
                run.Note("jOperationsPerCycle", n);
                run.Note("jIdle", idle ? 1 : 0);
                run.Finish(warmup, "J-" + op, new Dictionary<string, int> { ["JObject"] = Math.Max(created, 1) }, n, "high", 1);
            }
            Application.Quit();
        }

        void CreateIdle(string op, int n, RectTransform parent, GameObject[] objects, Layer1Run run, ref bool first, ref int created)
        {
            bool layout = op.EndsWith("layout", StringComparison.Ordinal);
            bool active = op.StartsWith("idle-active", StringComparison.Ordinal);
            if (layout)
            {
                parent.gameObject.AddComponent<VerticalLayoutGroup>();
                parent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            long before = run.Bytes();
            long start = Stopwatch.GetTimestamp();
            if (op != "idle-none")
            {
                for (int i = 0; i < n; i++)
                {
                    var item = new GameObject("Idle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(JProbe));
                    item.transform.SetParent(parent, false);
                    item.SetActive(active);
                    objects[i] = item;
                }
                created = n;
            }
            long ticks = Stopwatch.GetTimestamp() - start;
            // 作成そのものの時間は、cold と 1 サンプルとして残す（待機の費用は frames.frameMs を見る）。
            run.Spawn(ticks, run.Bytes() < 0 ? -1 : run.Bytes() - before, true, true);
            run.Spawn(ticks, run.Bytes() < 0 ? -1 : run.Bytes() - before, false, true);
        }

        int Cycle(string op, int n, RectTransform parentA, RectTransform parentB, GameObject[] objects, Transform[] transforms,
            Layer1Run run, bool measured, ref bool first)
        {
            // 前の周期の個体を片づけ、この周期の準備（計測しない）をする。
            for (int i = 0; i < n; i++) if (objects[i]) Destroy(objects[i]);
            switch (op)
            {
                case "newgo": case "newgo-rect": case "instantiate": break;
                case "addcomp": case "addcomp-image":
                    for (int i = 0; i < n; i++) objects[i] = new GameObject("J", typeof(RectTransform));
                    break;
                case "setactive-on":
                    for (int i = 0; i < n; i++) { objects[i] = Make(parentA); objects[i].SetActive(false); }
                    break;
                case "setactive-off": case "setactive-noop": case "setparent": case "setparent-noop": case "destroy":
                    for (int i = 0; i < n; i++) objects[i] = Make(parentA);
                    break;
                default: throw new ArgumentException("Unknown --layer1-jop " + op);
            }
            for (int i = 0; i < n; i++) transforms[i] = objects[i] ? objects[i].transform : null;
            var target = new GameObject[n];
            for (int i = 0; i < n; i++)
            {
                long before = run.Bytes();
                long start = Stopwatch.GetTimestamp();
                switch (op)
                {
                    case "newgo": target[i] = new GameObject("J"); break;
                    case "newgo-rect": target[i] = new GameObject("J", typeof(RectTransform)); break;
                    case "instantiate": target[i] = Instantiate(Template(parentA), parentA, false); break;
                    case "addcomp": objects[i].AddComponent<JProbe>(); break;
                    case "addcomp-image": objects[i].AddComponent<Image>(); break;
                    case "setactive-on": objects[i].SetActive(true); break;
                    case "setactive-off": objects[i].SetActive(false); break;
                    case "setactive-noop": objects[i].SetActive(true); break;
                    case "setparent": transforms[i].SetParent(parentB, false); break;
                    case "setparent-noop": transforms[i].SetParent(parentA, false); break;
                    case "destroy": Destroy(objects[i]); break;
                }
                long ticks = Stopwatch.GetTimestamp() - start;
                run.Spawn(ticks, before < 0 ? -1 : run.Bytes() - before, first, measured);
                first = false;
            }
            if (op is "newgo" or "newgo-rect" or "instantiate")
            {
                for (int i = 0; i < n; i++) objects[i] = target[i];
            }
            return n;
        }

        GameObject templateInstance;

        GameObject Template(RectTransform parent) => templateInstance;

        static GameObject Make(RectTransform parent)
        {
            var item = new GameObject("J", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(JProbe));
            item.transform.SetParent(parent, false);
            return item;
        }
    }
}
