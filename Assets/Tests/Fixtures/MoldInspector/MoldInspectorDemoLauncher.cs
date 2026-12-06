using DIecast.Prefabs;
using UnityEngine;

namespace DIecast.Tests.Fixtures.MoldInspector
{
    public sealed class MoldInspectorDemoLauncher : MonoBehaviour, ILifetimeSpawner
    {
        [Mold("InspectorDemo/Container")]
        ActionFactory<MoldInspectorDemoLabel> containerFactory;

        public void SpawnConfigure(SpawnerBuilder builder)
            => builder.Register<MoldInspectorDemoScope>().Inject(out containerFactory);

        void Start() => containerFactory.Spawn(new MoldInspectorDemoLabel("Container"));
    }
}
