using DIecast.Lifetimes;
using DIecast.Scopes;
using UnityEngine;

namespace DIecast.Tests.Fixtures.PreviewDemo
{
    // 入力が3つ（string、float、bool）の確認用部品。値の数の上限での動作を見る。
    public sealed class PreviewDemoBadge : MonoBehaviour, IInjectable, IViewBindable
    {
        PreviewDemoSkill skill;
        string shownName;
        float shownSize;
        bool shownFlipped;

        public void Injection(InjectableResolver resolver) => resolver.Inject(out skill);

        public ViewBinding View => ViewBinding.Of(
            source1: () => skill.Name,
            source2: () => skill.Size,
            source3: () => skill.Flipped,
            update: (label, size, flipped) =>
            {
                shownName = label;
                shownSize = size;
                shownFlipped = flipped;
            });

        void OnDrawGizmos()
            => PreviewDemoGizmo.Draw(transform, Color.yellow, shownSize, shownFlipped, "Badge: " + shownName);
    }
}
