using DIecast.Lifetimes;
using DIecast.Scopes;
using UnityEngine;

namespace DIecast.Tests.Fixtures.PreviewDemo
{
    // 入力が3つ（string、float、bool）の確認用部品。値の数の上限での動作を見る。
    // 文字（string）は上に出る文字、大きさ（float）は黄色い四角の一辺、bool は 45 度の回転になる。
    public sealed class PreviewDemoBadge : MonoBehaviour, IInjectable, IViewBindable
    {
        PreviewDemoSkill skill;

        public void Injection(InjectableResolver resolver) => resolver.Inject(out skill);

        public ViewBinding View => ViewBinding.Of(
            source1: () => skill.Name,
            source2: () => skill.Size,
            source3: () => skill.Flipped,
            update: (label, size, flipped) =>
            {
                // bool は向きの代わりに回転で見せる（白い四角は反転しても見分けられないため）。
                PreviewDemoShape.Draw(gameObject, PreviewDemoShape.White, Color.yellow, size, flipped ? 45f : 0f);
                PreviewDemoShape.Label(gameObject, "Badge: " + label);
            });
    }
}
