using DIecast.Lifetimes;
using DIecast.Scopes;
using UnityEngine;

namespace DIecast.Tests.Fixtures.PreviewDemo
{
    // 入力が1つ（Sprite）の確認用部品。CardDesign と同じ形で、取得は実行時だけ、描画は実行時とプレビューで共通。
    // Sprite を絵として出す。未入力のときは白い四角になる。
    public sealed class PreviewDemoIcon : MonoBehaviour, IInjectable, IViewBindable
    {
        PreviewDemoSkill skill;

        public void Injection(InjectableResolver resolver) => resolver.Inject(out skill);

        public ViewBinding View => ViewBinding.Of(
            source: () => skill.Icon,
            update: icon =>
            {
                PreviewDemoShape.Draw(gameObject, icon ? icon : PreviewDemoShape.White, Color.white, 1f, 0f);
                PreviewDemoShape.Label(gameObject, "Icon: " + (icon ? icon.name : "(none)"));
            });
    }
}
