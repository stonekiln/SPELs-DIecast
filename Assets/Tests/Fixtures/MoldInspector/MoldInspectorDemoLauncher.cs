using System;
using DIecast.Prefabs;
using UnityEngine;

namespace DIecast.Tests.Fixtures.MoldInspector
{
    public sealed class MoldInspectorDemoLauncher : MonoBehaviour, ILifetimeSpawner
    {
        [Mold("InspectorDemo/Container")]
        Factory<Action<MoldInspectorDemoLabel>> containerFactory;

        public void SpawnConfigure(SpawnerBuilder builder)
            => builder.Register().Inject(out containerFactory);

        void Start() => containerFactory.Spawn(new MoldInspectorDemoLabel("Container"));
    }
}
