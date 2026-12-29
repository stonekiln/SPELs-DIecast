#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Catalogs.Entries;
using DIecast.Prefabs.Molds;
using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine;

namespace DIecast.Editor
{
    // 配列を IReadOnlyList のまま返すと、利用者が配列へキャストして Bake 済みの対応表を書き換えられる。
    public class ReadOnlyViewTests
    {
        readonly List<Object> created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in created) Object.DestroyImmediate(item);
            created.Clear();
        }

        [Test]
        public void CatalogEntriesAreNotTheBackingArray()
        {
            var catalog = ScriptableObject.CreateInstance<PrefabCatalog>();
            created.Add(catalog);
            catalog.EditorSetEntries(new MoldEntry[0], new MoldDependency[0]);

            Assert.That(catalog.Entries, Is.Not.InstanceOf<MoldEntry[]>());
            Assert.That(catalog.Dependencies, Is.Not.InstanceOf<MoldDependency[]>());
        }

        [Test]
        public void CatalogViewFollowsAReplacedArrayAndIsReusedOtherwise()
        {
            var catalog = ScriptableObject.CreateInstance<PrefabCatalog>();
            created.Add(catalog);
            catalog.EditorSetEntries(new MoldEntry[0]);
            IReadOnlyList<MoldEntry> first = catalog.Entries;
            Assert.That(catalog.Entries, Is.SameAs(first));

            catalog.EditorSetEntries(new[] { new MoldEntry("A", null) });

            Assert.That(catalog.Entries.Count, Is.EqualTo(1));
            Assert.That(catalog.Entries[0].Path, Is.EqualTo("A"));
        }

        [Test]
        public void MetadataListsAreNotTheBackingArrays()
        {
            var host = new GameObject("Mold");
            created.Add(host);
            MoldMetadata metadata = host.AddComponent<MoldMetadata>();

            Assert.That(metadata.Components, Is.Not.InstanceOf<MonoBehaviour[]>());
            Assert.That(metadata.Spawners, Is.Not.InstanceOf<MonoBehaviour[]>());
            Assert.That(metadata.Bindings, Is.Not.InstanceOf<FactoryBinding[]>());
        }

        [Test]
        public void MetadataViewFollowsABake()
        {
            var host = new GameObject("Mold");
            created.Add(host);
            MoldMetadata metadata = host.AddComponent<MoldMetadata>();
            Assert.That(metadata.Components.Count, Is.EqualTo(0));

            metadata.EditorBake(new MonoBehaviour[] { metadata }, new FactoryBinding[0]);

            Assert.That(metadata.Components.Count, Is.EqualTo(1));
            Assert.That(metadata.Components[0], Is.SameAs(metadata));
        }
    }
}
