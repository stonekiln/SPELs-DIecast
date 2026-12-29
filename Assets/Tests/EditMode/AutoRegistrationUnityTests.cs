#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using DIecast.Prefabs.Molds;
using DIecast.Scopes;
using NUnit.Framework;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

namespace DIecast.Editor
{
    // スコープ型の Register を上書きしなければ、SPELs に参加する部品を型で自動登録する（E1）。
    [Category("UnityEditor")]
    public class AutoRegistrationUnityTests
    {
        readonly List<GameObject> created = new();

        [UnityTest]
        public IEnumerator DefaultRegisterRegistersParticipantsAndInjectsThemOnce()
        {
            yield return new EnterPlayMode();
            LifetimeObject scope = Build<DefaultScope>(typeof(AutoFirst), typeof(AutoSecond), typeof(AutoPlain));
            AutoFirst first = scope.Container.Resolve<AutoFirst>();
            Assert.That(first.InjectCount, Is.EqualTo(1));
            Assert.That(scope.Container.Resolve<AutoSecond>().InjectCount, Is.EqualTo(1));
            AssertNotRegistered<AutoPlain>(scope, "SPELs に参加しない部品は登録しない");
        }

        [UnityTest]
        public IEnumerator HandRegistrationIsNotRegisteredAgain([Values(false, true)] bool baseFirst)
        {
            yield return new EnterPlayMode();
            HandScope.BaseFirst = baseFirst;
            LifetimeObject scope = Build<HandScope>(typeof(AutoFirst), typeof(AutoSecond));
            AutoFirst first = scope.Container.Resolve<IAutoContract>() as AutoFirst;
            Assert.That(first, Is.Not.Null);
            Assert.That(first.InjectCount, Is.EqualTo(1));
            Assert.That(CountOf<AutoFirst>(scope), Is.EqualTo(1), "手で登録した1件だけになる");
            Assert.That(scope.Container.Resolve<AutoSecond>().InjectCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ComponentsOfTheSameTypeAreNotRegistered()
        {
            yield return new EnterPlayMode();
            LifetimeObject scope = Build<DefaultScope>(typeof(AutoFirst), typeof(AutoFirst), typeof(AutoSecond));
            AssertNotRegistered<AutoFirst>(scope);
            Assert.That(scope.Container.Resolve<AutoSecond>(), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator OverrideWithoutBaseRegistersNothing()
        {
            yield return new EnterPlayMode();
            LifetimeObject scope = Build<EmptyScope>(typeof(AutoFirst));
            AssertNotRegistered<AutoFirst>(scope);
        }

        [UnityTest]
        public IEnumerator HandRegistrationBeyondSixtyFourComponentsIsAlsoRemembered()
        {
            yield return new EnterPlayMode();
            Type[] types = new Type[70];
            for (int index = 0; index < types.Length; index++) types[index] = typeof(AutoPlain);
            types[69] = typeof(AutoFirst);
            HandScope.BaseFirst = true;
            LifetimeObject scope = Build<HandScope>(types);
            Assert.That(CountOf<AutoFirst>(scope), Is.EqualTo(1));
            Assert.That(((AutoFirst)scope.Container.Resolve<IAutoContract>()).InjectCount, Is.EqualTo(1));
        }

        // EnterPlayMode のドメイン再読み込みのあと、iterator のラムダが捕まえた変数は null に戻るので、ラムダは iterator の外に置く。
        static void AssertNotRegistered<T>(LifetimeObject scope, string message = null)
            => Assert.That(() => scope.Container.Resolve<T>(), Throws.InstanceOf<VContainerException>(), message);

        static int CountOf<T>(LifetimeObject scope) => scope.Container.Resolve<IReadOnlyList<T>>().Count;

        LifetimeObject Build<T>(params Type[] componentTypes) where T : LifetimeObject
        {
            GameObject model = new("auto registration model");
            created.Add(model);
            model.SetActive(false);
            List<MonoBehaviour> components = new();
            foreach (Type type in componentTypes) components.Add((MonoBehaviour)model.AddComponent(type));
            MoldMetadata metadata = model.AddComponent<MoldMetadata>();
            metadata.EditorBake(components.ToArray(), Array.Empty<FactoryBinding>());
            GameObject scopeObject = new(typeof(T).Name);
            created.Add(scopeObject);
            T scope = scopeObject.AddComponent<T>();
            var arguments = LifetimeArguments.Create();
            MoldTestTools.Call(scope, "Prepare", null, metadata, null, arguments, null, null, false);
            MoldTestTools.Call(scope, "BuildPrepared");
            return scope;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (GameObject instance in created)
            {
                if (instance) UnityEngine.Object.Destroy(instance);
            }
            created.Clear();
            yield return null;
            yield return new ExitPlayMode();
        }

        public class DefaultScope : LifetimeObject { }

        public class HandScope : LifetimeObject
        {
            public static bool BaseFirst;
            protected override void Register(ComponentRegister register)
            {
                if (BaseFirst) base.Register(register);
                register.ComponentInChild<AutoFirst>().As<IAutoContract>();
                if (!BaseFirst) base.Register(register);
            }
        }

        public class EmptyScope : LifetimeObject
        {
            protected override void Register(ComponentRegister register) { }
        }

        public interface IAutoContract { }

        public class AutoFirst : MonoBehaviour, IReleasable, IAutoContract
        {
            public int InjectCount;
            [Inject] public void Construct() => InjectCount++;
            public void Release() { }
        }

        public class AutoSecond : MonoBehaviour, IReleasable
        {
            public int InjectCount;
            [Inject] public void Construct() => InjectCount++;
            public void Release() { }
        }

        public class AutoPlain : MonoBehaviour { }
    }
}
