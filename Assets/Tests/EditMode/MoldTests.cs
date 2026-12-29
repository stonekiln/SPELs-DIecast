#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Prefabs;
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Catalogs.Entries;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor.Build;
using UnityEngine;

namespace DIecast.Editor
{
    public class MoldTests
    {
        readonly List<GameObject> created = new();
        static readonly HashSet<string> known = new(StringComparer.Ordinal) { "A", "B", "Unused" };

        [TestCase("")]
        [TestCase("/A")]
        [TestCase("../A")]
        [TestCase("A//B")]
        [TestCase("A.prefab")]
        [TestCase("A ")]
        public void InvalidLogicalPathsAreRejected(string path)
            => Assert.Throws<ArgumentException>(() => MoldPath.Normalize(path));

        [Test]
        public void WindowsSeparatorsBecomeLogicalSeparators()
            => Assert.That(MoldPath.Normalize("Stage\\Debug"), Is.EqualTo("Stage/Debug"));

        [TestCase(typeof(MissingMold), "SPELS0062")]
        [TestCase(typeof(EmptyMold), "SPELS0040")]
        [TestCase(typeof(UnknownMold), "SPELS0066")]
        [TestCase(typeof(WrongOwner), "SPELS0060")]
        [TestCase(typeof(StaticMold), "SPELS0061")]
        [TestCase(typeof(ReadonlyMold), "SPELS0061")]
        [TestCase(typeof(RepeatedParameters), "SPELS0033")]
        [TestCase(typeof(AttributeOnDelegate), "SPELS0059")]
        [TestCase(typeof(CustomDelegateMold), "SPELS0064")]
        [TestCase(typeof(TooManyParametersMold), "SPELS0064")]
        public void InvalidFactoryFieldsHaveActionableErrors(Type componentType, string message)
            => Assert.That(Assert.Throws<BuildFailedException>(() => MoldBaker.ValidateType(componentType, known)).Message,
                Does.Contain(message));

        [Test]
        public void ValidatedTypesAreCheckedOncePerBakeAndFailuresAreNotRemembered()
        {
            HashSet<Type> validated = new();
            HashSet<string> none = new(StringComparer.Ordinal);
            // 失敗した型は覚えない。何度でも同じ理由で止まる。
            Assert.Throws<BuildFailedException>(() => MoldBaker.ValidateOnce(typeof(UnknownMold), known, null, validated));
            Assert.That(validated.Contains(typeof(UnknownMold)), Is.False);
            Assert.Throws<BuildFailedException>(() => MoldBaker.ValidateOnce(typeof(UnknownMold), known, null, validated));
            // 通った型は覚え、同じ Bake の中では検査しない（知っているパスを空にしても止まらない）。
            MoldBaker.ValidateOnce(typeof(SupportedFactories), known, null, validated);
            Assert.That(validated, Does.Contain(typeof(SupportedFactories)));
            Assert.DoesNotThrow(() => MoldBaker.ValidateOnce(typeof(SupportedFactories), none, null, validated));
            // 覚える集合を渡さなければ、毎回検査する。
            Assert.Throws<BuildFailedException>(() => MoldBaker.ValidateOnce(typeof(SupportedFactories), none, null, null));
        }

        [Test]
        public void FactoryAndPooledFactoryFieldsOfSupportedDelegatesAreAccepted()
            => Assert.DoesNotThrow(() => MoldBaker.ValidateType(typeof(SupportedFactories), known));

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void OldLifecycleTableIsRejectedUntilRebaked(int oldFormat)
        {
            MoldMetadata metadata = MakeMetadata("scope");
            var format = typeof(MoldMetadata).GetField("format", BindingFlags.Instance | BindingFlags.NonPublic);
            format.SetValue(metadata, oldFormat);
            Assert.That(metadata.IsBaked, Is.False);
            metadata.EditorBake(Array.Empty<MonoBehaviour>(), Array.Empty<FactoryBinding>());
            Assert.That(metadata.IsBaked, Is.True);
            Assert.That(format.GetValue(metadata), Is.EqualTo(6));
        }

        [Test]
        public void BasePrivateFieldsAreValidatedAndSaved()
        {
            Assert.DoesNotThrow(() => MoldBaker.ValidateType(typeof(InheritedMold), known));
            Assert.That(MoldBaker.Fields(typeof(InheritedMold)).Any(field => field.Name == "fromBase"), Is.True);
        }

        [Test]
        public void MultipleRootsAndCyclesCollectOnlyReachableMolds()
        {
            MoldMetadata a = MakeMetadata("A", "B");
            MoldMetadata b = MakeMetadata("B", "A");
            MoldMetadata unused = MakeMetadata("Unused");
            var prefabs = new Dictionary<string, MoldMetadata> { ["A"] = a, ["B"] = b, ["Unused"] = unused };
            Assert.That(MoldBaker.Collect(new[] { "A", "B", "A" }, prefabs).Select(entry => entry.Path), Is.EqualTo(new[] { "A", "B" }));
            Assert.That(MoldBaker.Collect(Array.Empty<string>(), prefabs), Is.Empty);
        }

        [Test]
        public void DuplicateFactoryTypesRequireAnExplicitFieldName()
        {
            GameObject root = Make("Spawner");
            SameTypeMolds spawner = root.AddComponent<SameTypeMolds>();
            MoldMetadata metadata = root.AddComponent<MoldMetadata>();
            metadata.EditorBake(new MonoBehaviour[] { spawner }, new[]
            {
                Binding(spawner, "first", "A"), Binding(spawner, "second", "B")
            });
            Assert.That(Assert.Throws<InvalidOperationException>(() => MoldTestTools.CallMetadata(metadata, spawner, typeof(Factory<Action>), null)).Message,
                Does.Contain("nameof"));
            FactoryBinding selected = MoldTestTools.CallMetadata(metadata, spawner, typeof(Factory<Action>), "second");
            Assert.That(selected.Path, Is.EqualTo("B"));
        }

        [Test]
        public void BakedReferencesPointAtEachCloneAndIncludeInactiveChildren()
        {
            GameObject root = Make("Mold");
            GameObject child = Make("inactive child");
            child.transform.SetParent(root.transform, false);
            child.SetActive(false);
            SameTypeMolds spawner = child.AddComponent<SameTypeMolds>();
            MoldMetadata source = root.AddComponent<MoldMetadata>();
            source.EditorBake(new MonoBehaviour[] { spawner }, new[] { Binding(spawner, "first", "A") });
            MoldMetadata clone = UnityEngine.Object.Instantiate(source);
            created.Add(clone.gameObject);
            Assert.That(clone.Components[0], Is.Not.SameAs(spawner));
            Assert.That(clone.Components[0].transform.root, Is.SameAs(clone.transform));
            Assert.That(clone.Bindings[0].Owner, Is.SameAs(clone.Components[0]));
            Assert.That(clone.Components[0].gameObject.activeSelf, Is.False);
            Assert.That(clone.EditorComponents[0].Name, Is.EqualTo(nameof(SameTypeMolds)));
            Assert.That(clone.EditorComponents[0].Interfaces.Single().TypeId, Is.EqualTo(typeof(ILifetimeSpawner).AssemblyQualifiedName));
        }

        [Test]
        public void BakedInspectorDataKeepsNamesAndContractsAfterComponentIsMissing()
        {
            GameObject root = Make("Mold");
            InspectorSpawner spawner = root.AddComponent<InspectorSpawner>();
            MoldMetadata metadata = root.AddComponent<MoldMetadata>();
            metadata.EditorBake(new MonoBehaviour[] { spawner }, new[] { Binding(spawner, "first", "A") });

            UnityEngine.Object.DestroyImmediate(spawner);

            Assert.That(metadata.Components[0] == null, Is.True);
            Assert.That(metadata.Bindings[0].Owner == null, Is.True);
            Assert.That(metadata.Bindings[0].OwnerName, Is.EqualTo(nameof(InspectorSpawner)));
            MoldMetadata.ComponentInfo entry = metadata.EditorComponents.Single();
            Assert.That(entry.Name, Is.EqualTo(nameof(InspectorSpawner)));
            MoldMetadata.InterfaceInfo contract = entry.Interfaces.Single();
            Assert.That(contract.Name, Is.EqualTo(nameof(ILifetimeSpawner)));
            Assert.That(contract.Details, Is.Empty);
        }

        [Test]
        public void CatalogAttachmentIsAtomicAndSurvivesOneSceneDetaching()
        {
            MoldMetadata first = MakeMetadata("first");
            MoldMetadata other = MakeMetadata("other");
            PrefabCatalog a = ScriptableObject.CreateInstance<PrefabCatalog>();
            PrefabCatalog b = ScriptableObject.CreateInstance<PrefabCatalog>();
            a.EditorSetEntries(new[] { new MoldEntry("A", first) });
            b.EditorSetEntries(new[] { new MoldEntry("B", other), new MoldEntry("A", other) });
            try
            {
                MoldTestTools.Catalog("Attach", a);
                MoldTestTools.Catalog("Attach", a);
                Assert.Throws<InvalidOperationException>(() => MoldTestTools.Catalog("Attach", b));
                Assert.Throws<InvalidOperationException>(() => global::DIecast.Prefabs.MoldObjects.Load("B"));
                MoldTestTools.Catalog("Detach", a);
                Assert.That(global::DIecast.Prefabs.MoldObjects.Load("A"), Is.SameAs(first.gameObject));
            }
            finally
            {
                MoldTestTools.Catalog("Detach", a);
                UnityEngine.Object.DestroyImmediate(a);
                UnityEngine.Object.DestroyImmediate(b);
            }
        }

        static FactoryBinding Binding(MonoBehaviour owner, string member, string path)
            => new(owner, member, typeof(Factory<Action>).AssemblyQualifiedName, path);

        MoldMetadata MakeMetadata(string name, params string[] dependencies)
        {
            MoldMetadata metadata = Make(name).AddComponent<MoldMetadata>();
            metadata.EditorBake(Array.Empty<MonoBehaviour>(), dependencies.Select(path => Binding(metadata, path, path)).ToArray());
            return metadata;
        }

        GameObject Make(string name)
        {
            GameObject instance = new(name);
            created.Add(instance);
            return instance;
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (GameObject instance in created) if (instance) UnityEngine.Object.DestroyImmediate(instance);
            created.Clear();
        }

#pragma warning disable CS0169, CS0649
        public class MissingMold : MonoBehaviour, ILifetimeSpawner { Factory<Action> factory; public void SpawnConfigure(SpawnerBuilder builder) { } }
        public class EmptyMold : MonoBehaviour, ILifetimeSpawner { [Mold("")] Factory<Action> factory; public void SpawnConfigure(SpawnerBuilder builder) { } }
        public class UnknownMold : MonoBehaviour, ILifetimeSpawner { [Mold("Missing")] Factory<Action> factory; public void SpawnConfigure(SpawnerBuilder builder) { } }
        public class WrongOwner : MonoBehaviour { [Mold("A")] Factory<Action> factory; }
        public class StaticMold : MonoBehaviour, ILifetimeSpawner { [Mold("A")] static Factory<Action> factory; public void SpawnConfigure(SpawnerBuilder builder) { } }
        public class ReadonlyMold : MonoBehaviour, ILifetimeSpawner { [Mold("A")] readonly Factory<Action> factory; public void SpawnConfigure(SpawnerBuilder builder) { } }
        public class RepeatedParameters : MonoBehaviour, ILifetimeSpawner { [Mold("A")] Factory<Action<int, int>> factory; public void SpawnConfigure(SpawnerBuilder builder) { } }
        public class AttributeOnDelegate : MonoBehaviour, ILifetimeSpawner { [Mold("A")] Action factory; public void SpawnConfigure(SpawnerBuilder builder) { } }
        public class BaseMold : MonoBehaviour, ILifetimeSpawner { [Mold("A")] Factory<Action> fromBase; public void SpawnConfigure(SpawnerBuilder builder) { } }
        public class InheritedMold : BaseMold { }
        public delegate void CustomSpawn(int value);
        public class CustomDelegateMold : MonoBehaviour, ILifetimeSpawner { [Mold("A")] Factory<CustomSpawn> factory; public void SpawnConfigure(SpawnerBuilder builder) { } }
        public class TooManyParametersMold : MonoBehaviour, ILifetimeSpawner { [Mold("A")] Factory<Action<int, string, float, double>> factory; public void SpawnConfigure(SpawnerBuilder builder) { } }
        public class SupportedFactories : MonoBehaviour, ILifetimeSpawner
        {
            [Mold("A")] PooledFactory<Func<int, string>> pooledWithResult;
            [Mold("A")] PooledFactory<Action<int, string, float>> pooledWithoutResult;
            [Mold("B")] Factory<Func<float, int, string, double>> withThreeArguments;
            [Mold("B")] Factory<Func<float>> withResultOnly;
            public void SpawnConfigure(SpawnerBuilder builder) { }
        }
        public class SameTypeMolds : MonoBehaviour, ILifetimeSpawner
        {
            [Mold("A")] Factory<Action> first;
            [Mold("B")] Factory<Action> second;
            public void SpawnConfigure(SpawnerBuilder builder) { }
        }
        public class InspectorSpawner : MonoBehaviour, ILifetimeSpawner, IDisposable
        {
            public void SpawnConfigure(SpawnerBuilder builder) { }
            public void Dispose() { }
        }
#pragma warning restore CS0169, CS0649
    }

    internal static class MoldTestTools
    {
        internal static void Call(LifetimeObject owner, string method, params object[] arguments)
            => Invoke(typeof(LifetimeObject), owner, method, arguments);
        internal static FactoryBinding CallMetadata(MoldMetadata metadata, MonoBehaviour owner, Type factoryType, string fieldName)
            => (FactoryBinding)Invoke(typeof(MoldMetadata), metadata, "Select", new object[] { owner, factoryType, fieldName });
        internal static void Catalog(string method, PrefabCatalog catalog)
            => Invoke(typeof(global::DIecast.Prefabs.MoldObjects), null, method, new object[] { catalog });
        static object Invoke(Type declaringType, object target, string method, object[] arguments)
        {
            try { return declaringType.GetMethod(method, BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic).Invoke(target, arguments); }
            catch (TargetInvocationException exception)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
                throw;
            }
        }
    }
}
