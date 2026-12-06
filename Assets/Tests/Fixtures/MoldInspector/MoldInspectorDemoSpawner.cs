using DIecast.Prefabs;
using UnityEngine;

namespace DIecast.Tests.Fixtures.MoldInspector
{
    public sealed class MoldInspectorDemoSpawner : MonoBehaviour, ILifetimeSpawner
    {
        [Mold("InspectorDemo/Item")]
        ActionFactory<MoldInspectorDemoLabel> itemFactory;

        public void SpawnConfigure(SpawnerBuilder builder)
            => builder.Register<MoldInspectorDemoScope>().Inject(out itemFactory);

        void Start() => itemFactory.Spawn(new MoldInspectorDemoLabel("Item"));
    }
}
