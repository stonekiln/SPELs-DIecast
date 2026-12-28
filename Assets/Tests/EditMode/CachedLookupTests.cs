#pragma warning disable 0618 // 廃止予定の LifetimeOwnership が、2.0.0 まで今の動作を保つことを確かめる。
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DIecast.Editor
{
    // 解決結果や読み取り専用の窓を持ち回すようにした箇所が、今までの結果と変わらないことを確かめる。
    public class CachedLookupTests
    {
        readonly List<UnityEngine.Object> created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object instance in created)
            {
                if (instance) UnityEngine.Object.DestroyImmediate(instance);
            }
            created.Clear();
        }

        [TestCase("")]
        [TestCase("A//B")]
        [TestCase("A.prefab")]
        [TestCase("../A")]
        public void CatalogGetStillRejectsInvalidPaths(string path)
        {
            PrefabCatalog catalog = ScriptableObject.CreateInstance<PrefabCatalog>();
            created.Add(catalog);
            Assert.Throws<ArgumentException>(() => catalog.Get(path));
        }

        [Test]
        public void ScopeTypeFollowsTheStoredTypeNameAfterItWasResolved()
        {
            GameObject host = new("mold");
            created.Add(host);
            MoldMetadata metadata = host.AddComponent<MoldMetadata>();
            metadata.EditorSetScopeType(typeof(FirstScope));
            Assert.That(metadata.ScopeType, Is.EqualTo(typeof(FirstScope)));
            Assert.That(metadata.ScopeType, Is.EqualTo(typeof(FirstScope)), "2回目も同じ型");
            metadata.EditorSetScopeType(typeof(SecondScope));
            Assert.That(metadata.ScopeType, Is.EqualTo(typeof(SecondScope)), "型名を変えたら解決し直す");
            metadata.EditorSetScopeType(null);
            Assert.That(metadata.ScopeType, Is.Null);
        }

        [Test]
        public void ObjectWindowSeesObjectsTrackedAfterItWasTaken()
        {
            LifetimeOwnership ownership = new();
            IReadOnlyList<GameObject> window = ownership.Objects;
            Assert.That(window, Is.Empty);
            GameObject tracked = new("tracked");
            created.Add(tracked);
            ownership.Track(tracked);
            Assert.That(window, Is.EqualTo(new[] { tracked }));
            Assert.That(ownership.Objects, Is.SameAs(window));
        }

        public sealed class FirstScope { }
        public sealed class SecondScope { }
    }
}
