using DIecast.Prefabs;
using System;
using UnityEngine;

namespace DIecast.Samples.Shooting
{
    /// <summary>シーンに置き、砲台を1つ生成する。</summary>
    public class ShootingStarter : MonoBehaviour, ILifetimeSpawner
    {
        [Mold("Samples/Cannon")]
        Factory<Action<PopupLayer>> cannon;

        /// <summary>結果のポップアップを置く場所。指定が無ければ、このオブジェクトを使う。</summary>
        [SerializeField] Transform popupLayer;

        public void SpawnConfigure(SpawnerBuilder builder)
        {
            builder.Register().Inject(out cannon);
        }

        void Start()
        {
            cannon.Spawn(new PopupLayer(popupLayer ? popupLayer : transform));
        }
    }
}
