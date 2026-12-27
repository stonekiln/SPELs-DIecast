using DIecast.Prefabs;
using System;
using UnityEngine;

namespace DIecast.Tests.Fixtures.Recipes
{
    // 個体を作る側。シーンに置く。[Mold] には、Mold フォルダからの相対パス（拡張子なし）を書く。
    public class ShotSpawner : MonoBehaviour, ILifetimeSpawner
    {
        [Mold("Recipes/Shot")]
        PooledFactory<Func<ShotOrder, Shot>> shots;

        public void SpawnConfigure(SpawnerBuilder builder) => builder.Register().Inject(out shots, maxRetained: 32);

        // Func で受け取ると、戻り値が生成した個体の部品になる。戻った時点で、注入・表示の更新・購読・表示まで終わっている。
        public Shot Fire(ShotOrder order) => shots.Spawn(order);
    }
}
