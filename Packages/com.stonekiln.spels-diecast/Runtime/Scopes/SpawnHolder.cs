#pragma warning disable 0618 // LifetimePool と LifetimePoolStorage は 2.0.0 で internal にする予告つき。内部と契約の試験では使う。
using System;
using System.Collections.Generic;
using DIecast.Lifetimes.Pooling;
using UnityEngine;

namespace DIecast.Scopes
{
    // 表示親ごとに1つ置く見張り。表示親が壊れると OnDestroy が走るので、一度も active にならず
    // OnDestroy が届かない個体や、DI の親の下に残る個体を、ここから後始末する。
    // Mold のルートがスコープになる形では、非 active の子に付け、その下で個体を生成してから表示親へ移す。
    // 従来の形では、表示親の子の数を変えないよう、表示親の GameObject に直接付ける。
    [AddComponentMenu("")]
    internal sealed class SpawnHolder : MonoBehaviour
    {
        const string HolderName = "[SPELs-DIecast] Spawn Holder";
        readonly List<LifetimeObject> owners = new();
        readonly List<LifetimePool> pools = new();
        bool isCreationPlace;

        /// <summary>個体を非 active のまま生成する置き場を返す。表示親に無ければ作る。</summary>
        internal static SpawnHolder CreateUnder(Transform displayParent, LifetimeObject owner)
        {
            // 同じ表示親を使う束縛は1つを共有する。置き場が増えると、表示親の子の番号を保てない。
            for (int index = 0; index < displayParent.childCount; index++)
            {
                if (displayParent.GetChild(index).TryGetComponent(out SpawnHolder existing) && existing.isCreationPlace)
                    return existing.Add(owner);
            }
            GameObject holder = new(HolderName);
            // 作った直後の active な間に部品を付ける。一度も active にならなかった部品には OnDestroy が届かないため。
            SpawnHolder watcher = holder.AddComponent<SpawnHolder>();
            watcher.isCreationPlace = true;
            holder.SetActive(false);
            holder.transform.SetParent(displayParent, false);
            return watcher.Add(owner);
        }

        internal static SpawnHolder Attach(GameObject displayParent, LifetimeObject owner)
        {
            if (!displayParent.TryGetComponent(out SpawnHolder watcher)) watcher = displayParent.AddComponent<SpawnHolder>();
            return watcher.Add(owner);
        }

        SpawnHolder Add(LifetimeObject owner)
        {
            if (!owners.Contains(owner)) owners.Add(owner);
            return this;
        }

        internal void Watch(LifetimePool pool) => pools.Add(pool);

        // 空の Awake でも、Unity が「一度 active になった部品」として扱う根拠をコードに残す。
        void Awake() { }

        void OnDestroy()
        {
            foreach (LifetimePool pool in pools)
            {
                try
                {
                    // 一度でも active になったプールは、表示親と一緒に壊れるとき自分の OnDestroy が走る。届かないものだけを代わりに閉じる。
                    // 表示親が残ったまま置き場だけが壊されたときに、プールを使えなくしないためでもある。
                    if (pool && !pool.didAwake) pool.Dispose();
                }
                catch (Exception exception) { Debug.LogException(exception); }
            }
            foreach (LifetimeObject owner in owners)
            {
                try { owner?.CloseSpawnedBy(this); }
                catch (Exception exception) { Debug.LogException(exception); }
            }
            pools.Clear();
            owners.Clear();
        }
    }
}
