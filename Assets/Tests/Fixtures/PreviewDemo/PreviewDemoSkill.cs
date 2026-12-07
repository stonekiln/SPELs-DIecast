using UnityEngine;

namespace DIecast.Tests.Fixtures.PreviewDemo
{
    /// <summary>プレビュー確認用の部品が、実行時に注入で受け取る値（プレビューでは使わない）。</summary>
    public sealed class PreviewDemoSkill
    {
        public Sprite Icon { get; }
        public int Cost { get; }
        public Color Tint { get; }
        public string Name { get; }
        public float Size { get; }
        public bool Flipped { get; }

        public PreviewDemoSkill(Sprite icon, int cost, Color tint, string name, float size, bool flipped)
        {
            Icon = icon;
            Cost = cost;
            Tint = tint;
            Name = name;
            Size = size;
            Flipped = flipped;
        }
    }
}
