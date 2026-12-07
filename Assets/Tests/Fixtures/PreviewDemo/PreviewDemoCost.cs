using DIecast.Lifetimes;
using DIecast.Scopes;
using UnityEngine;

namespace DIecast.Tests.Fixtures.PreviewDemo
{
    // 入力が2つ（int と Color）の確認用部品。
    public sealed class PreviewDemoCost : MonoBehaviour, IInjectable, IViewBindable
    {
        PreviewDemoSkill skill;
        int shownCost;
        Color shownTint;

        public void Injection(InjectableResolver resolver) => resolver.Inject(out skill);

        public ViewBinding View => ViewBinding.Of(
            source1: () => skill.Cost,
            source2: () => skill.Tint,
            update: (cost, tint) =>
            {
                shownCost = cost;
                shownTint = tint;
                // コストが大きいほど大きい四角にして、int の入力が見た目に出るようにする。
                PreviewDemoShape.Draw(gameObject, PreviewDemoShape.White, tint, cost * 0.5f, 0f);
            });

        void OnDrawGizmos()
            => PreviewDemoGizmo.Draw(transform, shownTint, shownCost * 0.5f, false, "Cost: " + shownCost);
    }
}
