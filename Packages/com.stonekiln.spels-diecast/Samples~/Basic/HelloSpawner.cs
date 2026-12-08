using System;
using DIecast.Prefabs;
using UnityEngine;

namespace DIecast.Samples.Basic
{
    /// <summary>シーンに置き、Hello Mold から個体を生成する。</summary>
    public class HelloSpawner : MonoBehaviour, ILifetimeSpawner
    {
        // 論理パスは Mold を置くフォルダからの相対パス（拡張子なし）。
        [Mold("Samples/Hello")]
        Factory<Action<Greeting>> hello;

        public void SpawnConfigure(SpawnerBuilder builder)
        {
            builder.Register().Inject(out hello);
        }

        void Start()
        {
            hello.Spawn(new Greeting("SPELs-DIecast"));
        }
    }
}
