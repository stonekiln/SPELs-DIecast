using DIecast.Lifetimes.Lifecycle;
using DIecast.Prefabs.Molds;
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DIecast.Editor.Inspectors
{
    sealed class MoldPrefabPreview : IDisposable
    {
        readonly PreviewRenderUtility renderer;
        readonly Bounds bounds;

        internal MoldPrefabPreview(MoldMetadata metadata, int index)
        {
            renderer = new PreviewRenderUtility();
            try
            {
                // 元の Prefab ステージと分離し、入力値、部品、描画結果を複製側に閉じ込める。
                var clone = Object.Instantiate(metadata, new InstantiateParameters { scene = renderer.camera.gameObject.scene });
                MoldViewInputs row = clone.ViewInputs[index];
                ViewPreviewRunner.Run(row.Owner, row.Inputs.Select(input => input.Slot.Value).ToArray());
                ConfigureCanvases(clone);
                bounds = BoundsOf(row.Owner.gameObject);
            }
            catch
            {
                renderer.Cleanup();
                throw;
            }
        }

        internal void Draw(Rect area)
        {
            if (Event.current.type != EventType.Repaint || area.width < 1f || area.height < 1f) return;
            renderer.BeginPreview(area, GUIStyle.none);
            Texture result;
            try
            {
                float aspect = area.width / area.height;
                Camera camera = renderer.camera;
                camera.orthographic = true;
                camera.orthographicSize = Mathf.Max(0.05f, Mathf.Max(bounds.extents.y, bounds.extents.x / aspect)) * 1.15f;
                camera.transform.SetPositionAndRotation(bounds.center - Vector3.forward * Mathf.Max(2f, bounds.extents.z + 1f), Quaternion.identity);
                camera.nearClipPlane = 0.03f;
                camera.farClipPlane = Mathf.Max(20f, bounds.size.z + 10f);
                camera.clearFlags = CameraClearFlags.Color;
                camera.backgroundColor = new Color(0.16f, 0.16f, 0.16f, 1f);
                renderer.Render(true);
            }
            finally { result = renderer.EndPreview(); }
            if (result) GUI.DrawTexture(area, result, ScaleMode.StretchToFill, false);
        }

        void ConfigureCanvases(MoldMetadata clone)
        {
            foreach (RectTransform rect in clone.GetComponentsInChildren<RectTransform>(true))
            {
                if (!rect.GetComponentInParent<Canvas>(true)) rect.gameObject.AddComponent<Canvas>();
            }
            foreach (Canvas canvas in clone.GetComponentsInChildren<Canvas>(true))
            {
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = renderer.camera;
            }
            Canvas.ForceUpdateCanvases();
        }

        static Bounds BoundsOf(GameObject target)
        {
            var bounds = new Bounds(target.transform.position, Vector3.zero);
            foreach (Renderer item in target.GetComponentsInChildren<Renderer>(true)) bounds.Encapsulate(item.bounds);
            var corners = new Vector3[4];
            foreach (RectTransform rect in target.GetComponentsInChildren<RectTransform>(true))
            {
                rect.GetWorldCorners(corners);
                foreach (Vector3 corner in corners) bounds.Encapsulate(corner);
            }
            return bounds;
        }

        public void Dispose() => renderer.Cleanup();
    }
}
