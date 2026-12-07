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
            });

        void OnDrawGizmos()
            => PreviewDemoGizmo.Draw(transform, shownTint, 1f, false, "Cost: " + shownCost);
    }
}
