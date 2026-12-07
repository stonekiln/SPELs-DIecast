using DIecast.Lifetimes;
using DIecast.Scopes;
using UnityEngine;

namespace DIecast.Tests.Fixtures.PlacedPreview
{
    // 引数（string）だけで source が決まる部品。Prefab に保存するので、ファイル名とクラス名を揃えた MonoBehaviour にする。
    public sealed class PlacedArgumentView : MonoBehaviour, IViewBindable, IInjectable
    {
        string label;
        public void Injection(InjectableResolver resolver) => resolver.Inject(out label);
        public ViewBinding View => ViewBinding.Of(() => label, text => name = "Label " + text);
    }
}
