using DIecast.Lifetimes;
using DIecast.Scopes;
using UnityEngine;

namespace DIecast.Tests.Fixtures.PreviewDemo
{
    // 入力が2つ（int と Color）の確認用部品。
    // コスト（int）が大きいほど大きい四角、色（Color）がその色になる。コスト 1 で一辺 0.5 ユニット。
    public sealed class PreviewDemoCost : MonoBehaviour, IInjectable, IViewBindable
    {
        PreviewDemoSkill skill;

        public void Injection(InjectableResolver resolver) => resolver.Inject(out skill);

        public ViewBinding View => ViewBinding.Of(
            source1: () => skill.Cost,
            source2: () => skill.Tint,
            update: (cost, tint) =>
            {
                PreviewDemoShape.Draw(gameObject, PreviewDemoShape.White, tint, cost * 0.5f, 0f);
                PreviewDemoShape.Label(gameObject, "Cost: " + cost);
            });
    }
}
