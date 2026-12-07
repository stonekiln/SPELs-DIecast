using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace DIecast.Tests.Fixtures.PreviewDemo
{
    // 描画結果を Scene ビューで見分けるための確認用。入力を変えると枠の色・大きさ・向き・文字が変わる。
    // アセットを使わないので、Sprite やフォントの有無に依存せずプレビューの動作だけを確認できる。
    static class PreviewDemoGizmo
    {
        internal static void Draw(Transform at, Color color, float size, bool flipped, string label)
        {
#if UNITY_EDITOR
            // 未入力の Color は透明、float は 0 になるので、見えるように下限を置く。
            Gizmos.color = new Color(color.r, color.g, color.b, 1f);
            float edge = Mathf.Max(size, 0.2f);
            Vector3 center = at.position;
            Gizmos.DrawWireCube(center, new Vector3(edge, edge, 0.01f));
            Vector3 direction = flipped ? Vector3.left : Vector3.right;
            Gizmos.DrawLine(center, center + direction * edge * 0.5f);
            Handles.Label(center + Vector3.up * (edge * 0.6f), label);
#endif
        }
    }
}
