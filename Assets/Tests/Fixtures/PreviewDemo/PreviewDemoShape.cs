using UnityEngine;

namespace DIecast.Tests.Fixtures.PreviewDemo
{
    // 確認用の部品が、描画結果を SpriteRenderer で Scene ビューに出すための共通処理。
    // Gizmo だけだと「複製が出ていない」のか「Gizmo が描かれない」のか区別できないため、実際の描画物を使う。
    // SpriteRenderer は update の中で足すので、プレビューでは複製にだけ付き、元の Prefab には付かない。
    static class PreviewDemoShape
    {
        static Sprite white;

        /// <summary>Sprite が未入力でも見えるようにする、1 ユニット四方の白い四角。</summary>
        internal static Sprite White => white ? white : white = CreateWhite();

        internal static void Draw(GameObject target, Sprite sprite, Color color, float size, float angle)
        {
            if (!target.TryGetComponent(out SpriteRenderer renderer)) renderer = target.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            // 未入力の Color は透明なので、色だけ使って不透明にする。
            renderer.color = new Color(color.r, color.g, color.b, 1f);
            // Sprite ごとの元の大きさに関わらず、横幅が size ユニットになるようにそろえる。
            float edge = Edge(size);
            target.transform.localScale = Vector3.one * (edge / Mathf.Max(sprite.bounds.size.x, 0.0001f));
            target.transform.localEulerAngles = new Vector3(0f, 0f, angle);
        }

        // 未入力の float や int は 0 なので、見えるように下限を置く。
        internal static float Edge(float size) => Mathf.Max(size, 0.2f);

        static Sprite CreateWhite()
        {
            Texture2D texture = Texture2D.whiteTexture;
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.width);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
