#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Prefabs;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using NUnit.Framework;
using System;
using UnityEngine;

namespace DIecast.Editor
{
    // Register<TScope> を廃止し、スコープ型を MoldMetadata から取る。型の設定漏れは、最初の生成ではなく Spawner の登録時に分かる。
    public sealed class SpawnerScopeTypeTests
    {
        GameObject spawner;
        GameObject mold;

        [SetUp]
        public void SetUp() => spawner = new GameObject("spawner");

        [TearDown]
        public void TearDown()
        {
            if (spawner) UnityEngine.Object.DestroyImmediate(spawner);
            if (mold) UnityEngine.Object.DestroyImmediate(mold);
        }

        [Test]
        public void MoldWithoutScopeTypeFailsWhenTheSpawnerRegisters()
        {
            SpawnerBuilder builder = new(spawner.transform, null);
            GameObject untyped = Mold(null);

            var exception = Assert.Throws<InvalidOperationException>(() => builder.Register(untyped).Inject(out Factory<Action> _));
            Assert.That(exception.Message, Does.Contain("SPELS0004"));
        }

        [Test]
        public void ScopeTypeThatIsNotALifetimeObjectIsRejected()
        {
            SpawnerBuilder builder = new(spawner.transform, null);
            GameObject wrong = Mold(typeof(NotAScope));

            var exception = Assert.Throws<InvalidOperationException>(() => builder.Register(wrong).Inject(out Factory<Action> _));
            Assert.That(exception.Message, Does.Contain("SPELS0006").And.Contain("LifetimeObject"));
        }

        [Test]
        public void MissingScopeTypeNameIsReportedWithItsName()
        {
            SpawnerBuilder builder = new(spawner.transform, null);
            GameObject renamed = Mold(typeof(ValidScope));
            var metadata = renamed.GetComponent<MoldMetadata>();
            using (var serialized = new UnityEditor.SerializedObject(metadata))
            {
                serialized.FindProperty("scopeTypeName").stringValue = "DIecast.Editor.RenamedScope, DIecast.Tests.Editor";
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            var exception = Assert.Throws<InvalidOperationException>(() => builder.Register(renamed).Inject(out Factory<Action> _));
            Assert.That(exception.Message, Does.Contain("RenamedScope"));
        }

        [Test]
        public void ScopeTypeFromTheMoldAllowsTheRegistration()
        {
            SpawnerBuilder builder = new(spawner.transform, null);
            GameObject valid = Mold(typeof(ValidScope));

            Assert.DoesNotThrow(() => builder.Register(valid).Inject(out Factory<Action> _));
        }

        GameObject Mold(Type scope)
        {
            mold = new GameObject("mold");
            MoldMetadata metadata = mold.AddComponent<MoldMetadata>();
            metadata.EditorBake(Array.Empty<MonoBehaviour>(), Array.Empty<FactoryBinding>());
            if (scope != null) metadata.EditorSetScopeType(scope);
            return mold;
        }

        sealed class NotAScope { }

        sealed class ValidScope : LifetimeObject
        {
            protected override void Install(ContainerInstaller installer) { }
            protected override void Register(ComponentRegister register) { }
        }
    }
}
