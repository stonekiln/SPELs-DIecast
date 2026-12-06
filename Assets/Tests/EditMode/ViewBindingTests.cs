using DIecast.Lifetimes;
using DIecast.Lifetimes.Lifecycle;
using DIecast.Scopes;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using VContainer;
using Object = UnityEngine.Object;

namespace DIecast.Editor
{
    public sealed class ViewBindingTests
    {
        [Test]
        public void DescriptionReadsParameterNamesAndTypesWithoutCallingDelegates()
        {
            int calls = 0;
            ViewBinding one = ViewBinding.Of(() => ++calls, value => calls++, () => calls++);
            ViewBinding two = ViewBinding.Of(() => ++calls, () => ++calls == 0, (count, enabled) => calls++);
            ViewBinding three = ViewBinding.Of(() => ++calls, () => "label", () => 0.5f,
                (cost, label, opacity) => calls++, () => calls++);

            Assert.That(one.Describe().Select(input => input.Name), Is.EqualTo(new[] { "value" }));
            Assert.That(two.Describe().Select(input => input.Type), Is.EqualTo(new[] { typeof(int), typeof(bool) }));
            Assert.That(three.Describe().Select(input => input.Name), Is.EqualTo(new[] { "cost", "label", "opacity" }));
            Assert.That(three.Describe().Select(input => input.Type), Is.EqualTo(new[] { typeof(int), typeof(string), typeof(float) }));
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void RuntimeUsesLifecycleOrderAndReusesOneBindingAcrossUses()
        {
            GameObject root = new("Bound view test");
            try
            {
                RecordedView component = root.AddComponent<RecordedView>();
                var legacy = new LegacyView(component.Calls);
                using var container = new ContainerBuilder().Build();
                var events = new LifecycleEventHub(new(), new(), new());
                using var runner = new LifecycleRunner(new object[] { component, legacy }, events,
                    null, null, () => { }, returnToPool: () => { });

                var resolver = new InjectableResolver(container);
                component.SkipValueInjection = true;
                runner.Run(resolver);
                events.Release.OnNext(new ReleaseRequest());
                runner.Run(resolver);

                string[] order = { "Injection", "Injected", "source", "update:12", "legacy", "updated", "Subscribe" };
                Assert.That(component.Calls, Is.EqualTo(order.Concat(order)));
                Assert.That(component.BindingCount, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void PreviewUsesSameUpdateWithInputAndDoesNotSubscribe()
        {
            GameObject root = new("Bound view preview test");
            try
            {
                RecordedView component = root.AddComponent<RecordedView>();
                ViewPreviewRunner.Run(component, new object[] { 37 });

                Assert.That(component.Calls, Is.EqualTo(new[] { "Injection", "Injected", "update:37" }));
                Assert.That(component.InjectedValue, Is.Zero);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void FailedInjectedCallbackStopsPreviewBeforeViewIsRead()
        {
            GameObject root = new("Preview failure test");
            try
            {
                RecordedView component = root.AddComponent<RecordedView>();
                var failure = new InvalidOperationException("Injected failed");
                component.InjectedFailure = failure;
                Assert.That(Assert.Throws<InvalidOperationException>(() => ViewPreviewRunner.Run(component, new object[] { 1 })),
                    Is.SameAs(failure));
                Assert.That(component.BindingCount, Is.Zero);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void BakeRejectsCompetingViewInterfaces()
        {
            Assert.That(Assert.Throws<BuildFailedException>(() => MoldBaker.ValidateType(typeof(ConflictingView), new HashSet<string>())).Message,
                Does.Contain(nameof(ConflictingView)));
        }

        [Test]
        public void UnityCanInspectAndCloneAClosedGenericInputSlot()
        {
            InputHost source = ScriptableObject.CreateInstance<InputHost>();
            InputHost clone = null;
            var texture = new Texture2D(2, 2);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f);
            try
            {
                source.Store(new PreviewInput { cost = 4, icon = sprite, values = new List<int> { 8, 9 } });
                using var serialized = new SerializedObject(source);
                SerializedProperty input = serialized.FindProperty("slot").FindPropertyRelative("value");
                Assert.That(input, Is.Not.Null);
                Assert.That(input.FindPropertyRelative("cost").intValue, Is.EqualTo(4));
                Assert.That(input.FindPropertyRelative("icon").objectReferenceValue, Is.SameAs(sprite));

                clone = Object.Instantiate(source);
                Assert.That(clone.Read().cost, Is.EqualTo(4));
                Assert.That(clone.Read().icon, Is.SameAs(sprite));
                Assert.That(clone.Read().values, Is.EqualTo(new[] { 8, 9 }));
            }
            finally
            {
                if (clone) Object.DestroyImmediate(clone);
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }

        public sealed class RecordedView : MonoBehaviour, IViewBindable, IInjectable, IUsageSubscriber
        {
            internal readonly List<string> Calls = new();
            internal int BindingCount;
            internal int InjectedValue = -1;
            internal bool SkipValueInjection;
            internal Exception InjectedFailure;

            public ViewBinding View
            {
                get
                {
                    BindingCount++;
                    return ViewBinding.Of(Read, Draw, () => Calls.Add("updated"));
                }
            }

            public void Injection(InjectableResolver resolver)
            {
                Calls.Add("Injection");
                if (!SkipValueInjection) resolver.Inject(out InjectedValue);
                resolver.Injected.Subscribe(() =>
                {
                    Calls.Add("Injected");
                    if (InjectedFailure != null) throw InjectedFailure;
                });
            }

            public void Subscribe(SubscriptionContext context) => Calls.Add("Subscribe");

            int Read()
            {
                Calls.Add("source");
                return 12;
            }

            void Draw(int cost) => Calls.Add($"update:{cost}");
        }

        sealed class LegacyView : IViewUpdatable
        {
            readonly List<string> calls;
            internal LegacyView(List<string> calls) => this.calls = calls;
            public void UpdateView(ViewContext context) => calls.Add("legacy");
        }

        public sealed class ConflictingView : MonoBehaviour, IViewBindable, IViewUpdatable
        {
            public ViewBinding View => throw new NotSupportedException();
            public void UpdateView(ViewContext context) { }
        }

        [Serializable]
        public struct PreviewInput
        {
            public int cost;
            public Sprite icon;
            public List<int> values;
        }

        [Serializable]
        abstract class Slot { }

        [Serializable]
        sealed class Slot<T> : Slot
        {
            [SerializeField] internal T value;
        }

        public sealed class InputHost : ScriptableObject
        {
            [SerializeReference] Slot slot;
            public void Store(PreviewInput value) => slot = new Slot<PreviewInput> { value = value };
            public PreviewInput Read() => ((Slot<PreviewInput>)slot).value;
        }
    }
}
