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

        /// <summary>
        /// 文字を、owner の位置の少し上に出す。Gizmo は Prefab モードの複製では描かれなかったので、
        /// 実際の TextMesh を使う。owner の回転や拡大に引きずられないよう、親（Mold のルート）の子に置く。
        /// </summary>
        internal static void Label(GameObject owner, string text)
        {
            Transform parent = owner.transform.parent ? owner.transform.parent : owner.transform;
            string name = owner.name + " Label";
            Transform child = parent.Find(name);
            GameObject labelObject = child ? child.gameObject : new GameObject(name);
            if (!child)
            {
                labelObject.transform.SetParent(parent, false);
                labelObject.hideFlags = owner.hideFlags;
            }
            labelObject.transform.localPosition = owner.transform.localPosition + new Vector3(0f, 1.6f, -0.01f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!font) return;
            if (!labelObject.TryGetComponent(out TextMesh textMesh)) textMesh = labelObject.AddComponent<TextMesh>();
            textMesh.font = font;
            textMesh.text = string.IsNullOrEmpty(text) ? "(empty)" : text;
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.fontSize = 48;
            textMesh.characterSize = 0.08f;
            textMesh.color = Color.white;
            MeshRenderer renderer = labelObject.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = font.material;
            // 四角（SpriteRenderer）の後ろに隠れないよう、描画順を後ろにする。
            renderer.sortingOrder = 10;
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
