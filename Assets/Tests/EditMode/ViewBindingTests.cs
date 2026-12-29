#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Editor.Inspectors;
using DIecast.Lifetimes;
using DIecast.Lifetimes.Lifecycle;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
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
                events.End.OnNext(new EndRequest());
                runner.Run(resolver);

                string[] order = { "Injection", "Injected", "source", "update:12", "legacy", "updated", "Subscribe" };
                // プール返却時は引数をクリアした後に再注入される。
                Assert.That(component.Calls, Is.EqualTo(order.Concat(new[] { "Injection" }).Concat(order)));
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
            MoldViewInputProbe source = ScriptableObject.CreateInstance<MoldViewInputProbe>();
            MoldViewInputProbe clone = null;
            var texture = new Texture2D(2, 2);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f);
            try
            {
                source.Value = new MoldViewValue<PreviewInput>(
                    new PreviewInput { cost = 4, icon = sprite, values = new List<int> { 8, 9 } });
                using var serialized = new SerializedObject(source);
                using var slot = serialized.FindProperty("Value");
                using var input = slot.FindPropertyRelative("value");
                Assert.That(input, Is.Not.Null);
                Assert.That(input.FindPropertyRelative("cost").intValue, Is.EqualTo(4));
                Assert.That(input.FindPropertyRelative("icon").objectReferenceValue, Is.SameAs(sprite));

                clone = Object.Instantiate(source);
                var value = (PreviewInput)clone.Value.Value;
                Assert.That(value.cost, Is.EqualTo(4));
                Assert.That(value.icon, Is.SameAs(sprite));
                Assert.That(value.values, Is.EqualTo(new[] { 8, 9 }));
            }
            finally
            {
                if (clone) Object.DestroyImmediate(clone);
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void RebuildPreservesInputAndPreviewOnlyUpdatesTheClone()
        {
            GameObject root = new("Mold input");
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var component = root.AddComponent<BakedPreviewView>();
                var metadata = root.AddComponent<MoldMetadata>();
                var targets = new MonoBehaviour[] { component };
                metadata.EditorBake(targets, Array.Empty<FactoryBinding>(), MoldViewInputBaker.Build(metadata, targets));

                using (var serialized = new SerializedObject(metadata))
                {
                    using var input = serialized.FindProperty("viewInputs.Array.data[0].inputs.Array.data[0].slot.value");
                    Assert.That(input, Is.Not.Null);
                    input.intValue = 37;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }

                metadata.EditorBake(targets, Array.Empty<FactoryBinding>(), MoldViewInputBaker.Build(metadata, targets));
                var clone = Object.Instantiate(metadata, new InstantiateParameters { scene = scene });
                MoldViewInputs row = clone.ViewInputs.Single();
                ViewPreviewRunner.Run(row.Owner, row.Inputs.Select(input => input.Slot.Value).ToArray());

                Assert.That((int)metadata.ViewInputs.Single().Inputs.Single().Slot.Value, Is.EqualTo(37));
                Assert.That(row.Owner.name, Is.EqualTo("Cost 37"));
                Assert.That(component.name, Is.EqualTo("Mold input"));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PreviewAppliesEveryViewComponentOfTheMoldToOneClone()
        {
            GameObject root = new("Mold preview");
            try
            {
                var cost = root.AddComponent<BakedPreviewView>();
                var tint = root.AddComponent<BakedTintView>();
                MoldMetadata metadata = BakeViews(root, cost, tint);
                SetInput(metadata, 0, value => value.intValue = 37);
                SetInput(metadata, 1, value => value.stringValue = "red");

                MoldScenePreview.Open(metadata);

                GameObject clone = MoldScenePreview.CloneOf(metadata);
                Assert.That(MoldScenePreview.IsPreviewing(metadata), Is.True);
                Assert.That(MoldScenePreview.FailuresOf(metadata), Is.Empty);
                Assert.That(clone.name, Is.EqualTo("Cost 37"));
                Assert.That(clone.GetComponent<BakedTintView>().Applied, Is.EqualTo("red"));
                // 元には何も書き込まない。
                Assert.That(root.name, Is.EqualTo("Mold preview"));
                Assert.That(tint.Applied, Is.Null);

                MoldScenePreview.CloseAll();
                Assert.That(MoldScenePreview.IsPreviewing(metadata), Is.False);
                Assert.That(MoldScenePreview.CloneOf(metadata) == null, Is.True);
            }
            finally
            {
                MoldScenePreview.CloseAll();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OneFailingViewDoesNotStopTheOtherViewsFromPreviewing()
        {
            GameObject root = new("Mold preview failure");
            try
            {
                var failing = root.AddComponent<ThrowingView>();
                var tint = root.AddComponent<BakedTintView>();
                MoldMetadata metadata = BakeViews(root, failing, tint);
                // 入力が初期値のままの部品は実行されないので、失敗する部品にも値を入れる。
                SetInput(metadata, 0, value => value.intValue = 5);
                SetInput(metadata, 1, value => value.stringValue = "blue");

                MoldScenePreview.Open(metadata);

                Assert.That(MoldScenePreview.FailuresOf(metadata).Count, Is.EqualTo(1));
                Assert.That(MoldScenePreview.FailuresOf(metadata)[0].Component, Does.Contain(nameof(ThrowingView)));
                Assert.That(MoldScenePreview.FailuresOf(metadata)[0].Message, Does.Contain("boom"));
                Assert.That(MoldScenePreview.CloneOf(metadata).GetComponent<BakedTintView>().Applied, Is.EqualTo("blue"));
            }
            finally
            {
                MoldScenePreview.CloseAll();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PreviewFollowsChangesOfTheOriginalAndIgnoresUnchangedOnes()
        {
            GameObject root = new("Mold preview follow");
            try
            {
                var tint = root.AddComponent<BakedTintView>();
                MoldMetadata metadata = BakeViews(root, tint);
                SetInput(metadata, 0, value => value.stringValue = "red");
                MoldScenePreview.Open(metadata);
                GameObject first = MoldScenePreview.CloneOf(metadata);

                // 元が変わっていなければ作り直さない。複製自身の更新が元の変更と見なされないことも確かめる。
                Assert.That(MoldScenePreview.RebuildIfSourceChanged(), Is.False);
                Assert.That(MoldScenePreview.CloneOf(metadata) == first, Is.True);

                root.transform.localScale = new Vector3(2f, 2f, 2f);
                SetInput(metadata, 0, value => value.stringValue = "green");
                Assert.That(MoldScenePreview.RebuildIfSourceChanged(), Is.True);

                GameObject second = MoldScenePreview.CloneOf(metadata);
                Assert.That(first == null, Is.True);
                Assert.That(second.transform.localScale, Is.EqualTo(new Vector3(2f, 2f, 2f)));
                Assert.That(second.GetComponent<BakedTintView>().Applied, Is.EqualTo("green"));
                Assert.That(MoldScenePreview.RebuildIfSourceChanged(), Is.False);
            }
            finally
            {
                MoldScenePreview.CloseAll();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PreviewLeavesViewsWithInitialInputsUntouched()
        {
            GameObject root = new("Mold preview initial");
            try
            {
                var cost = root.AddComponent<BakedPreviewView>();
                var tint = root.AddComponent<BakedTintView>();
                MoldMetadata metadata = BakeViews(root, cost, tint);
                // 入力が初期値（int は 0）のままの部品は、update を実行せず元の見た目のままにする。
                SetInput(metadata, 1, value => value.stringValue = "red");

                MoldScenePreview.Open(metadata);

                Assert.That(MoldScenePreview.FailuresOf(metadata), Is.Empty);
                Assert.That(MoldScenePreview.CloneOf(metadata).name, Is.EqualTo("Mold preview initial (Preview)"));
                Assert.That(MoldScenePreview.CloneOf(metadata).GetComponent<BakedTintView>().Applied, Is.EqualTo("red"));

                // 入力を初期値以外にすると、自動追従でその部品も反映される。
                SetInput(metadata, 0, value => value.intValue = 37);
                Assert.That(MoldScenePreview.RebuildIfSourceChanged(), Is.True);
                Assert.That(MoldScenePreview.CloneOf(metadata).name, Is.EqualTo("Cost 37"));
            }
            finally
            {
                MoldScenePreview.CloseAll();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void PreviewStaysOnWhileSavingAndRebuildsAfterwards()
        {
            GameObject root = new("Mold preview save");
            try
            {
                var cost = root.AddComponent<BakedPreviewView>();
                MoldMetadata metadata = BakeViews(root, cost);
                SetInput(metadata, 0, value => value.intValue = 12);
                MoldScenePreview.Open(metadata);

                // Prefab の保存（Auto Save を含む）の間は複製だけ取り除くが、プレビューはオンのままにする。
                MoldScenePreview.SuspendForSave();
                Assert.That(MoldScenePreview.CloneOf(metadata), Is.Null);
                Assert.That(MoldScenePreview.IsPreviewing(metadata), Is.True);

                // 保存の後の次の更新で複製が作り直される。
                MoldScenePreview.Tick();
                Assert.That(MoldScenePreview.CloneOf(metadata), Is.Not.Null);
                Assert.That(MoldScenePreview.CloneOf(metadata).name, Is.EqualTo("Cost 12"));
                Assert.That(MoldScenePreview.IsPreviewing(metadata), Is.True);
            }
            finally
            {
                MoldScenePreview.CloseAll();
                Object.DestroyImmediate(root);
            }
        }

        static MoldMetadata BakeViews(GameObject root, params MonoBehaviour[] targets)
        {
            var metadata = root.AddComponent<MoldMetadata>();
            metadata.EditorBake(targets, Array.Empty<FactoryBinding>(), MoldViewInputBaker.Build(metadata, targets));
            return metadata;
        }

        // 行番号は MoldViewInputBaker.Build に渡した部品の並びと同じ。
        static void SetInput(MoldMetadata metadata, int row, Action<SerializedProperty> assign)
        {
            using var serialized = new SerializedObject(metadata);
            using var value = serialized.FindProperty($"viewInputs.Array.data[{row}].inputs.Array.data[0].slot.value");
            Assert.That(value, Is.Not.Null);
            assign(value);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void BakeReportsTheComponentAndTypeOfAnUnsupportedInput()
        {
            GameObject root = new("Unsupported view");
            try
            {
                var component = root.AddComponent<UnsupportedView>();
                var metadata = root.AddComponent<MoldMetadata>();
                var failure = Assert.Throws<BuildFailedException>(() => MoldViewInputBaker.Build(metadata, new MonoBehaviour[] { component }));
                Assert.That(failure.Message, Does.Contain(nameof(UnsupportedView)).And.Contain("Dictionary"));
            }
            finally { Object.DestroyImmediate(root); }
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

        public sealed class BakedPreviewView : MonoBehaviour, IViewBindable
        {
            public ViewBinding View => ViewBinding.Of(() => 12, cost => name = $"Cost {cost}");
        }

        public sealed class BakedTintView : MonoBehaviour, IViewBindable
        {
            public string Applied { get; private set; }
            public ViewBinding View => ViewBinding.Of(() => "tint", label => Applied = label);
        }

        public sealed class ThrowingView : MonoBehaviour, IViewBindable
        {
            public ViewBinding View => ViewBinding.Of(() => 1, value => throw new InvalidOperationException("boom"));
        }

        public sealed class UnsupportedView : MonoBehaviour, IViewBindable
        {
            public ViewBinding View => ViewBinding.Of(() => new Dictionary<string, int>(), costs => { });
        }
    }
}
