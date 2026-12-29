#pragma warning disable 0618 // 2.0.0 で internal にする予告つきの型を試験する。
using DIecast.Events;
using DIecast.Lifetimes;
using DIecast.Lifetimes.Pooling;
using DIecast.Prefabs;
using NUnit.Framework;
using R3;
using System;
using System.Collections.Generic;
using VContainer;

namespace DIecast.Editor
{
    // 最適化計画の「先-12」⑥: 引数の入れ物を使い回す Factory（SharedArguments）の再入と失敗の契約。
    // A1・A2・A4 で呼び出し段や引数の持ち方を変えても、同じ Factory の入れ子の呼び出しと、失敗後の次の呼び出しが壊れないことを固定する。
    public class FactoryContractTests
    {
        static IObjectResolver ContainerOf(LifetimeArguments arguments, Action<IContainerBuilder> extra = null)
        {
            ContainerBuilder builder = new();
            builder.RegisterEventHub<LifecycleEventHub>();
            arguments.Own().Register(builder);
            extra?.Invoke(builder);
            return builder.Build();
        }

        static T Read<T>(LifetimeArguments arguments)
        {
            using IObjectResolver container = ContainerOf(arguments);
            return container.Resolve<T>();
        }

        [Test]
        public void NestedCallOfTheSameFactoryGetsItsOwnValuesAndLeavesTheOuterValuesIntact()
        {
            List<string> trace = new();
            List<LifetimeArguments> seen = new();
            Action<int> spawn = null;
            spawn = FactoryDelegates.ForAction<int>(arguments =>
            {
                seen.Add(arguments);
                int value = Read<int>(arguments);
                trace.Add("enter:" + value);
                if (value == 1) spawn(2);
                trace.Add("leave:" + Read<int>(arguments));
                return null;
            });

            spawn(1);

            Assert.That(trace, Is.EqualTo(new[] { "enter:1", "enter:2", "leave:2", "leave:1" }));
            Assert.That(seen.Count, Is.EqualTo(2));
            Assert.That(seen[0].IsShared, Is.True, "再入しない呼び出しは使い回す入れ物を使う");
            Assert.That(seen[1].IsShared, Is.False, "入れ子の呼び出しは新しい入れ物を使う");
            Assert.That(seen[1], Is.Not.SameAs(seen[0]));

            spawn(3);
            Assert.That(seen[2], Is.SameAs(seen[0]), "入れ子を終えたあとは、また同じ入れ物を使い回す");
            Assert.That(trace.GetRange(trace.Count - 2, 2), Is.EqualTo(new[] { "enter:3", "leave:3" }));
        }

        [Test]
        public void NestedCallWorksForEveryArityAndTheSharedContainerIsEmptyAfterwards()
        {
            List<string> trace = new();
            Action zero = null;
            Action<int> one = null;
            Action<int, string> two = null;
            Action<int, string, double> three = null;
            LifetimeArguments sharedOne = null, sharedTwo = null, sharedThree = null;
            int zeroDepth = 0;
            zero = FactoryDelegates.ForAction(arguments =>
            {
                trace.Add("zero:" + zeroDepth + ":" + arguments.IsShared);
                if (zeroDepth++ == 0) zero();
                return null;
            });
            one = FactoryDelegates.ForAction<int>(arguments =>
            {
                sharedOne ??= arguments;
                if (Read<int>(arguments) == 1) one(2);
                return null;
            });
            two = FactoryDelegates.ForAction<int, string>(arguments =>
            {
                sharedTwo ??= arguments;
                if (Read<int>(arguments) == 1) two(2, "inner");
                trace.Add("two:" + Read<int>(arguments) + Read<string>(arguments));
                return null;
            });
            three = FactoryDelegates.ForAction<int, string, double>(arguments =>
            {
                sharedThree ??= arguments;
                if (Read<int>(arguments) == 1) three(2, "inner", 2.5);
                trace.Add("three:" + Read<int>(arguments) + Read<string>(arguments) + Read<double>(arguments));
                return null;
            });

            zero();
            one(1);
            two(1, "outer");
            three(1, "outer", 1.5);

            Assert.That(trace, Is.EqualTo(new[]
            {
                "zero:0:True", "zero:1:False",
                "two:2inner", "two:1outer",
                "three:2inner2.5", "three:1outer1.5",
            }));
            Assert.That(Read<int>(sharedOne), Is.Zero, "呼び出しのあとに値を持ち続けない");
            Assert.That((Read<int>(sharedTwo), Read<string>(sharedTwo)), Is.EqualTo((0, (string)null)));
            Assert.That((Read<int>(sharedThree), Read<string>(sharedThree), Read<double>(sharedThree)), Is.EqualTo((0, (string)null, 0.0)));
        }

        [Test]
        public void ExceptionFromAcquireClearsTheSharedValuesAndTheNextCallStillSharesTheContainer()
        {
            List<LifetimeArguments> seen = new();
            bool fail = true;
            Action<string> spawn = FactoryDelegates.ForAction<string>(arguments =>
            {
                seen.Add(arguments);
                if (fail) throw new InvalidOperationException("acquire failed");
                return null;
            });

            Assert.Throws<InvalidOperationException>(() => spawn("first"));
            Assert.That(Read<string>(seen[0]), Is.Null, "失敗しても値を持ち続けない");
            fail = false;
            spawn("second");
            Assert.That(seen[1], Is.SameAs(seen[0]), "失敗のあとも使い回す入れ物へ戻る");
            Assert.That(seen[1].IsShared, Is.True);
        }

        [Test]
        public void ExceptionFromANestedCallPropagatesAndTheOuterCallStillRestoresItsState()
        {
            List<LifetimeArguments> seen = new();
            Action<int> spawn = null;
            spawn = FactoryDelegates.ForAction<int>(arguments =>
            {
                seen.Add(arguments);
                int value = Read<int>(arguments);
                if (value == 1)
                {
                    Assert.Throws<InvalidOperationException>(() => spawn(-1));
                }
                else if (value < 0)
                {
                    throw new InvalidOperationException("inner failed");
                }
                return null;
            });

            spawn(1);
            spawn(2);
            Assert.That(seen.Count, Is.EqualTo(3));
            Assert.That(seen[1].IsShared, Is.False);
            Assert.That(seen[2], Is.SameAs(seen[0]), "入れ子の失敗のあとも、外側が終われば共有の入れ物へ戻る");
        }

        [Test]
        public void DuplicateAndReservedArgumentTypesThrowAtEveryCall()
        {
            Action<int, int> duplicate = FactoryDelegates.ForAction<int, int>(arguments => null);
            Assert.Throws<ArgumentException>(() => duplicate(1, 2));
            Assert.Throws<ArgumentException>(() => duplicate(3, 4));

            Action<int, int, string> duplicateInThree = FactoryDelegates.ForAction<int, int, string>(arguments => null);
            Assert.Throws<ArgumentException>(() => duplicateInThree(1, 2, "x"));

            Action<LifecycleEventHub> reserved = FactoryDelegates.ForAction<LifecycleEventHub>(arguments => null);
            Assert.Throws<ArgumentException>(() => reserved(null));
            Action<LifetimeArguments> reservedArguments = FactoryDelegates.ForAction<LifetimeArguments>(arguments => null);
            Assert.Throws<ArgumentException>(() => reservedArguments(null));
        }

        [Test]
        public void FailureToResolveTheResultSendsDestroyToTheInstanceAndRethrowsTheSameFailure()
        {
            int destroyRequests = 0;
            InvalidOperationException failure = new("constructor failed");
            Func<int, Boom> spawn = FactoryDelegates.ForFunc<int, Boom>(arguments =>
            {
                Boom.Failure = failure;
                IObjectResolver container = ContainerOf(arguments, builder => builder.Register<Boom>(VContainer.Lifetime.Transient));
                container.Resolve<LifecycleEventHub>().Destroy.Subscribe(_ => destroyRequests++);
                return container;
            });

            Exception thrown = Assert.Catch<Exception>(() => spawn(7));

            Exception root = thrown;
            while (root.InnerException != null) root = root.InnerException;
            Assert.That(root, Is.SameAs(failure), "元の失敗が（VContainer の包みを除いて）そのまま届く");
            Assert.That(destroyRequests, Is.EqualTo(1), "結果を作れなかった個体は、Destroy要求で破棄させる");

            Func<int, Boom> again = spawn;
            Assert.Catch<Exception>(() => again(8));
            Assert.That(destroyRequests, Is.EqualTo(2), "失敗のあとも、次の呼び出しは同じ規則で動く");
        }

        [Test]
        public void ResultTypesOfValueNullAndReferenceKindsAreReturnedAsResolved()
        {
            Func<int, double> valueResult = FactoryDelegates.ForFunc<int, double>(arguments
                => ContainerOf(arguments, builder => builder.Register<double>(_ => 2.5, VContainer.Lifetime.Transient)));
            Assert.That(valueResult(1), Is.EqualTo(2.5));

            Func<string> nullResult = FactoryDelegates.ForFunc<string>(arguments
                => ContainerOf(arguments, builder => builder.Register<string>(_ => null, VContainer.Lifetime.Transient)));
            Assert.That(nullResult(), Is.Null);

            Func<int, string, Plain> referenceResult = FactoryDelegates.ForFunc<int, string, Plain>(arguments
                => ContainerOf(arguments, builder => builder.Register<Plain>(VContainer.Lifetime.Transient)));
            Plain plain = referenceResult(4, "four");
            Assert.That((plain.Count, plain.Text), Is.EqualTo((4, "four")));
        }

        [Test]
        public void ResultConstructorMayCallTheSameFactoryAgainBecauseTheSharedValuesAreAlreadyCleared()
        {
            Func<int, Parent> spawn = null;
            spawn = FactoryDelegates.ForFunc<int, Parent>(arguments
                => ContainerOf(arguments, builder =>
                {
                    builder.Register<Parent>(VContainer.Lifetime.Transient);
                    builder.RegisterInstance<Func<int, Parent>>(value => spawn(value));
                }));

            Parent parent = spawn(1);

            Assert.That(parent.Value, Is.EqualTo(1));
            Assert.That(parent.Child, Is.Not.Null);
            Assert.That(parent.Child.Value, Is.EqualTo(2), "結果の作成中の呼び出しは、自分の値を受け取る");
            Assert.That(parent.Child.Child, Is.Null);
            Assert.That(spawn(5).Value, Is.EqualTo(5));
        }

        public sealed class Plain
        {
            public int Count { get; }
            public string Text { get; }
            public Plain(int count, string text) { Count = count; Text = text; }
        }

        public sealed class Boom
        {
            internal static Exception Failure;
            public Boom(int value) => throw Failure;
        }

        public sealed class Parent
        {
            public int Value { get; }
            public Parent Child { get; }
            public Parent(int value, Func<int, Parent> spawn)
            {
                Value = value;
                if (value == 1) Child = spawn(2);
            }
        }
    }
}
