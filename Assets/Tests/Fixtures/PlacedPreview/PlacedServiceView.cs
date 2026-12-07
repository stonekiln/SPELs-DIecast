using DIecast.Lifetimes;
using DIecast.Scopes;
using UnityEngine;

namespace DIecast.Tests.Fixtures.PlacedPreview
{
    public sealed class PlacedPreviewService { public string Label => "service"; }

    // 引数以外のサービスに依存する部品。プレビューでは実物が作れないので、表示入力で描く。
    public sealed class PlacedServiceView : MonoBehaviour, IViewBindable, IInjectable
    {
        PlacedPreviewService service;
        public string Applied { get; private set; }
        public void Injection(InjectableResolver resolver) => resolver.Inject(out service);
        public ViewBinding View => ViewBinding.Of(() => service.Label, text => Applied = text);
    }
}
