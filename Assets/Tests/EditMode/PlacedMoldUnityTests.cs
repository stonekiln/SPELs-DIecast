#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using DIecast.Prefabs;
using DIecast.Prefabs.Catalogs;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using DIecast.Scopes.Roots;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using Object = UnityEngine.Object;

namespace DIecast.Editor
{
    public sealed class PlacedMoldArgumentTests
    {
        [Test]
        public void StoredValuesRegisterByTheirDeclaredTypes()
        {
            var arguments = LifetimeArguments.Create();
            new MoldViewValue<int>(0).AddArgumentTo(arguments);
            new MoldViewValue<long>(7).AddArgumentTo(arguments);
            new MoldViewValue<float>(2.5f).AddArgumentTo(arguments);
            new MoldViewValue<string>("Mold").AddArgumentTo(arguments);

            var builder = new ContainerBuilder();
            arguments.Register(builder);
            using IObjectResolver container = builder.Build();
            Assert.That(container.Resolve<int>(), Is.Zero);
            Assert.That(container.Resolve<long>(), Is.EqualTo(7L));
            Assert.That(container.Resolve<float>(), Is.EqualTo(2.5f));
            Assert.That(container.Resolve<string>(), Is.EqualTo("Mold"));
        }
    }

    [Category("UnityEditor")]
    public sealed class PlacedMoldUnityTests
    {
        readonly List<GameObject> created = new();
        readonly List<string> calls = new();
        PrefabCatalog catalog;

        [UnityTest]
        public IEnumerator BootstrapStartsPlacedMoldsInOrderAndKeepsSceneTransforms()
        {
            yield return new EnterPlayMode();

            GameObject anchor = MakeObject("Scene anchor");
            MoldMetadata parent = MakeMold("Parent", anchor.transform, 7);
            GameObject gap = MakeObject("Intermediate Transform", parent.transform);
            MoldMetadata child = MakeMold("Child", gap.transform, 42);
            MoldMetadata inactive = MakeMold("Inactive", parent.transform, 99);
            inactive.gameObject.SetActive(false);
            MoldMetadata inactiveChild = MakeMold("Under inactive", inactive.transform, 100);
            Vector3 parentPosition = parent.transform.position;
            Vector3 childPosition = child.transform.position;

            GameObject holder = MakeObject("Scene data");
            holder.SetActive(false);
            var sceneData = holder.AddComponent<MoldMetadata>();
            sceneData.EditorBake(Array.Empty<MonoBehaviour>(), Array.Empty<FactoryBinding>(), Array.Empty<MoldViewInputs>(), new[]
            {
                new MoldPlacement(parent, null),
                new MoldPlacement(child, parent),
                new MoldPlacement(inactive, parent),
                new MoldPlacement(inactiveChild, inactive)
            });
            catalog = ScriptableObject.CreateInstance<PrefabCatalog>();
            holder.AddComponent<MoldSceneBootstrap>().EditorConfigure(sceneData, catalog);
            holder.SetActive(true);

            var root = holder.GetComponent<RootLifetimeScope>();
            var parentScope = parent.GetComponent<PlacedScope>();
            var childScope = child.GetComponent<PlacedScope>();
            Assert.That(parentScope.Parent, Is.SameAs(root));
            Assert.That(childScope.Parent, Is.SameAs(parentScope));
            Assert.That(parent.transform.parent, Is.SameAs(anchor.transform));
            Assert.That(child.transform.parent, Is.SameAs(gap.transform));
            Assert.That(parent.transform.position, Is.EqualTo(parentPosition));
            Assert.That(child.transform.position, Is.EqualTo(childPosition));
            Assert.That(parent.GetComponent<Probe>().Argument, Is.EqualTo(7));
            Assert.That(child.GetComponent<Probe>().Argument, Is.EqualTo(42));
            Assert.That(calls, Is.EqualTo(new[]
            {
                "Parent: Injection", "Parent: UpdateView", "Parent: Subscribe",
                "Child: Injection", "Child: UpdateView", "Child: Subscribe"
            }));
            Assert.That(inactive.GetComponent<PlacedScope>(), Is.Null);
            Assert.That(inactiveChild.GetComponent<PlacedScope>(), Is.Null);

            child.GetComponent<Probe>().Events.End.OnNext(new());
            yield return null;
            Assert.That((bool)child, Is.False);
            Assert.That((bool)parent, Is.True);
            Assert.That(calls[^1], Is.EqualTo("Child: Release"));

            Object.Destroy(holder);
            yield return null;
            yield return null;
            Assert.That((bool)parent, Is.False);
            Assert.That((bool)anchor, Is.True);
            Assert.That(calls[^1], Is.EqualTo("Parent: Release"));
        }

        MoldMetadata MakeMold(string objectName, Transform parent, int value)
        {
            GameObject instance = MakeObject(objectName, parent);
            var probe = instance.AddComponent<Probe>();
            probe.Calls = calls;
            var metadata = instance.AddComponent<MoldMetadata>();
            metadata.EditorBake(new MonoBehaviour[] { probe }, Array.Empty<FactoryBinding>());
            metadata.EditorSetArgumentSlots(new[] { new MoldArgumentSlot(typeof(int), new MoldViewValue<int>(value)) });
            using var serialized = new SerializedObject(metadata);
            using SerializedProperty scope = serialized.FindProperty("scopeTypeName");
            scope.stringValue = typeof(PlacedScope).AssemblyQualifiedName;
            using SerializedProperty slots = serialized.FindProperty("argumentSlots");
            using SerializedProperty slot = slots.GetArrayElementAtIndex(0);
            using SerializedProperty assigned = slot.FindPropertyRelative("assigned");
            assigned.boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return metadata;
        }

        GameObject MakeObject(string objectName, Transform parent = null)
        {
            var instance = new GameObject(objectName);
            created.Add(instance);
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = new Vector3(1, 2, 3);
            return instance;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            foreach (GameObject instance in created)
            {
                if (instance) Object.Destroy(instance);
            }
            created.Clear();
            calls.Clear();
            if (catalog) Object.Destroy(catalog);
            yield return null;
            yield return new ExitPlayMode();
        }

        [MoldArgument(typeof(int))]
        public sealed class PlacedScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) { }
            protected override void Register(ComponentRegister register) { }
        }

        public sealed class Probe : MonoBehaviour, ISubscribingViewUpdater, IReleasable
        {
            public List<string> Calls { private get; set; }
            public int Argument { get; private set; }
            public LifecycleEventHub Events { get; private set; }

            public void Injection(InjectableResolver resolver)
            {
                resolver.Inject(out int argument);
                resolver.Inject(out LifecycleEventHub events);
                Argument = argument;
                Events = events;
                Calls.Add(name + ": Injection");
            }

            public void UpdateView(ViewContext context) => Calls.Add(name + ": UpdateView");
            public void Subscribe(SubscriptionContext context) => Calls.Add(name + ": Subscribe");
            public void Release() => Calls.Add(name + ": Release");
        }
    }
}
