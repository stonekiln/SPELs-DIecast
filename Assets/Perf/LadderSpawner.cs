using System;
using DIecast.Prefabs;
using UnityEngine;

namespace Layer1Perf
{
    public sealed class LadderSpawner : MonoBehaviour, ILifetimeSpawner
    {
        [Mold("Layer1/Parts1")] Factory<Func<LadderPayload, LadderPart>> plain1;
        [Mold("Layer1/Parts32")] Factory<Func<LadderPayload, LadderPart>> plain32;
        [Mold("Layer1/Parts1")] PooledFactory<Func<LadderPayload, LadderPart>> pooled1;
        [Mold("Layer1/Parts32")] PooledFactory<Func<LadderPayload, LadderPart>> pooled32;

        public void SpawnConfigure(SpawnerBuilder builder)
        {
            int retained = Math.Max(1, Layer1Run.IntArg("n", 100));
            builder.Register().Inject(out plain1, nameof(plain1));
            builder.Register().Inject(out plain32, nameof(plain32));
            builder.Register().Inject(out pooled1, nameof(pooled1), maxRetained: retained);
            builder.Register().Inject(out pooled32, nameof(pooled32), maxRetained: retained);
        }

        internal Func<LadderPayload, LadderPart> Select(bool pooled, int count)
        {
            if (pooled) return count == 1 ? pooled1.Spawn : pooled32.Spawn;
            return count == 1 ? plain1.Spawn : plain32.Spawn;
        }
    }
}
