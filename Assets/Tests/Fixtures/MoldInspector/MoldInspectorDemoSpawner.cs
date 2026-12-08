using System;
using DIecast.Prefabs;
using UnityEngine;

namespace DIecast.Tests.Fixtures.MoldInspector
{
    public sealed class MoldInspectorDemoSpawner : MonoBehaviour, ILifetimeSpawner
    {
        [Mold("InspectorDemo/Item")]
        Factory<Action<MoldInspectorDemoLabel>> itemFactory;

        public void SpawnConfigure(SpawnerBuilder builder)
            => builder.Register().Inject(out itemFactory);

        void Start() => itemFactory.Spawn(new MoldInspectorDemoLabel("Item"));
    }
}
