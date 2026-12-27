using System;
using System.Collections.Generic;
using System.Linq;
using DIecast.Scopes;
using DIecast.Scopes.Ownership;
using NUnit.Framework;

namespace DIecast.Editor
{
    // 預かりの規則と再入。GameObject の代わりに、OnEnable・OnDisable を好きな処理にできる偽物を使う。
    public sealed class OwnedObjectsTests
    {
        sealed class Thing
        {
            internal bool IsActive = true;
            internal bool IsDestroyed;
            internal int DestroyCount;
            internal bool ThrowsOnDestroy;
            internal Action OnEnable;
            internal Action OnDisable;
        }

        readonly struct ThingAccess : IOwnedAccess<Thing>
        {
            public bool IsAlive(Thing target) => !target.IsDestroyed;
            public bool IsActive(Thing target) => target.IsActive;
            public void SetActive(Thing target, bool active)
            {
                target.IsActive = active;
                (active ? target.OnEnable : target.OnDisable)?.Invoke();
            }
            public void Destroy(Thing target)
            {
                target.DestroyCount++;
                if (target.ThrowsOnDestroy) throw new InvalidOperationException("destroy");
                target.IsDestroyed = true;
            }
        }

        OwnedObjects<Thing, ThingAccess> owned;

        [SetUp]
        public void Create() => owned = new OwnedObjects<Thing, ThingAccess>();

        void Show()
        {
            owned.BeginUsage();
            owned.SetVisible(true);
        }

        [Test]
        public void FollowMatchesTheScopeEvenWhenTrackedLate()
        {
            var before = new Thing();
            owned.Track(before, OwnedLifetime.Scope, OwnedVisibility.Follow);
            Assert.That(before.IsActive, Is.False);
            Show();
            var late = new Thing();
            owned.Track(late, OwnedLifetime.Scope, OwnedVisibility.Follow);
            Assert.That(before.IsActive && late.IsActive, Is.True);
            owned.EndUsage();
            Assert.That(before.IsActive || late.IsActive, Is.False);
        }

        // 1.x の互換。以前からの Track は、表示中でもその場で隠す。
        [Test]
        public void OldTrackStillHidesImmediately()
        {
            Show();
            var target = new Thing();
            owned.TrackHidden(target);
            Assert.That(target.IsActive, Is.False);
            owned.TrackHidden(target);
            Assert.That(owned.Count, Is.EqualTo(1));
        }

        // 閉じたまま始まるポップアップを、前の使用で開いたままにしても、次の使用は閉じて始まる。
        [Test]
        public void RestoreReturnsToTheStateAtTrackingOnEveryUse()
        {
            var closed = new Thing { IsActive = false };
            var open = new Thing();
            owned.Track(closed, OwnedLifetime.Scope, OwnedVisibility.Restore);
            owned.Track(open, OwnedLifetime.Scope, OwnedVisibility.Restore);
            for (int use = 0; use < 2; use++)
            {
                Show();
                Assert.That(closed.IsActive, Is.False);
                Assert.That(open.IsActive, Is.True);
                closed.IsActive = true;
                open.IsActive = false;
                owned.EndUsage();
                Assert.That(closed.IsActive, Is.False);
            }
        }

        [Test]
        public void ManualIsNeverShownOrHiddenButIsDestroyed()
        {
            var target = new Thing { IsActive = false };
            owned.Track(target, OwnedLifetime.Scope, OwnedVisibility.Manual);
            Show();
            Assert.That(target.IsActive, Is.False);
            owned.Dispose();
            Assert.That(target.DestroyCount, Is.EqualTo(1));
        }

        [Test]
        public void UsageObjectsAreDestroyedAndForgottenAtTheEndOfEachUse()
        {
            var kept = new Thing();
            owned.Track(kept, OwnedLifetime.Scope, OwnedVisibility.Follow);
            for (int use = 0; use < 3; use++)
            {
                Show();
                var temporary = new Thing();
                owned.Track(temporary, OwnedLifetime.Usage, OwnedVisibility.Follow);
                owned.EndUsage();
                Assert.That(temporary.DestroyCount, Is.EqualTo(1));
                Assert.That(owned, Is.EqualTo(new[] { kept }));
            }
        }

        [Test]
        public void UsageIsRejectedOutsideAUse()
        {
            Assert.That(() => owned.Track(new Thing(), OwnedLifetime.Usage, OwnedVisibility.Follow), Throws.InvalidOperationException.With.Message.Contains("SPELS0109"));
            owned.BeginUsage();
            Assert.That(() => owned.Track(new Thing(), OwnedLifetime.Usage, OwnedVisibility.Follow), Throws.Nothing, "表示の前（Injection など）は使用の中");
            owned.EndUsage();
            Assert.That(() => owned.Track(new Thing(), OwnedLifetime.Usage, OwnedVisibility.Follow), Throws.InvalidOperationException);
        }

        [Test]
        public void SameObjectWithAnotherPolicyIsRejectedUntilUntracked()
        {
            var target = new Thing();
            owned.Track(target, OwnedLifetime.Scope, OwnedVisibility.Follow);
            Assert.That(() => owned.Track(target, OwnedLifetime.Scope, OwnedVisibility.Follow), Throws.Nothing);
            Assert.That(() => owned.Track(target, OwnedLifetime.Scope, OwnedVisibility.Manual), Throws.InvalidOperationException.With.Message.Contains("SPELS0110"));
            Assert.That(owned.Untrack(target), Is.True);
            Assert.That(owned.Untrack(target), Is.False);
            Assert.That(() => owned.Track(target, OwnedLifetime.Scope, OwnedVisibility.Manual), Throws.Nothing);
            Assert.That(owned.Count, Is.EqualTo(1));
        }

        [Test]
        public void RootKeepsItsPolicyWhateverTheUserAsks()
        {
            var root = new Thing();
            owned.TrackRoot(root);
            owned.Track(root, OwnedLifetime.Scope, OwnedVisibility.Manual);
            Assert.That(owned.Untrack(root), Is.False);
            Show();
            Assert.That(root.IsActive, Is.True);
        }

        [Test]
        public void DisposedTrackerRejectsNewObjects()
        {
            owned.Dispose();
            Assert.That(() => owned.Track(new Thing(), OwnedLifetime.Scope, OwnedVisibility.Follow), Throws.TypeOf<ObjectDisposedException>());
            Assert.That(owned.Untrack(new Thing()), Is.False);
        }

        [Test]
        public void DestroyedObjectIsRejectedAndDroppedFromTheList()
        {
            Assert.That(() => owned.Track(new Thing { IsDestroyed = true }, OwnedLifetime.Scope, OwnedVisibility.Follow), Throws.ArgumentNullException);
            var target = new Thing();
            owned.Track(target, OwnedLifetime.Scope, OwnedVisibility.Follow);
            target.IsDestroyed = true;
            Show();
            Assert.That(owned.Count, Is.Zero);
            owned.Dispose();
            Assert.That(target.DestroyCount, Is.Zero);
        }

        // 以前は走査中の追加で「Collection was modified」になり、生成が失敗した。
        [Test]
        public void TrackingFromOnEnableDoesNotBreakTheTraversal()
        {
            var added = new Thing();
            var first = new Thing();
            var last = new Thing();
            first.OnEnable = () => owned.Track(added, OwnedLifetime.Scope, OwnedVisibility.Follow);
            owned.Track(first, OwnedLifetime.Scope, OwnedVisibility.Follow);
            owned.Track(last, OwnedLifetime.Scope, OwnedVisibility.Follow);
            Show();
            Assert.That(added.IsActive && last.IsActive, Is.True);
            Assert.That(owned, Is.EqualTo(new[] { first, last, added }));
        }

        [Test]
        public void ObjectsThatKeepAddingObjectsDoNotLoopForever()
        {
            int created = 0;
            void AddAnother()
            {
                if (++created > 100) Assert.Fail("走査が終わらない");
                var next = new Thing { IsActive = false, OnEnable = () => { } };
                owned.Track(next, OwnedLifetime.Scope, OwnedVisibility.Follow);
            }
            for (int index = 0; index < 3; index++) owned.Track(new Thing { OnEnable = AddAnother }, OwnedLifetime.Scope, OwnedVisibility.Follow);
            Show();
            Assert.That(created, Is.EqualTo(3));
        }

        [Test]
        public void TrackingTheSameObjectFromItsOwnOnDisableAddsItOnce()
        {
            var target = new Thing();
            target.OnDisable = () => owned.Track(target, OwnedLifetime.Scope, OwnedVisibility.Follow);
            owned.Track(target, OwnedLifetime.Scope, OwnedVisibility.Follow);
            Assert.That(owned.Count, Is.EqualTo(1));
        }

        [Test]
        public void UntrackDuringTheTraversalSkipsTheRemovedObjectOnly()
        {
            var removed = new Thing();
            var last = new Thing();
            int countInside = -1;
            var first = new Thing
            {
                OnEnable = () =>
                {
                    owned.Untrack(removed);
                    countInside = owned.Count;
                    Assert.That(owned[1], Is.SameAs(last), "走査の途中でも、外れたものは見えない");
                }
            };
            owned.Track(first, OwnedLifetime.Scope, OwnedVisibility.Follow);
            owned.Track(removed, OwnedLifetime.Scope, OwnedVisibility.Follow);
            owned.Track(last, OwnedLifetime.Scope, OwnedVisibility.Follow);
            Show();
            Assert.That(removed.IsActive, Is.False);
            Assert.That(last.IsActive, Is.True);
            Assert.That(countInside, Is.EqualTo(2));
            Assert.That(owned.ToArray(), Is.EqualTo(new[] { first, last }));
        }

        [Test]
        public void TheLastVisibilityWinsWhenItChangesDuringTheTraversal()
        {
            var last = new Thing();
            var first = new Thing { OnEnable = () => owned.SetVisible(false) };
            owned.Track(first, OwnedLifetime.Scope, OwnedVisibility.Follow);
            owned.Track(last, OwnedLifetime.Scope, OwnedVisibility.Follow);
            Show();
            Assert.That(first.IsActive || last.IsActive, Is.False);
        }

        [Test]
        public void DisposeFromOnEnableStopsTheTraversalSafely()
        {
            var last = new Thing();
            var first = new Thing { OnEnable = () => owned.Dispose() };
            owned.Track(first, OwnedLifetime.Scope, OwnedVisibility.Follow);
            owned.Track(last, OwnedLifetime.Scope, OwnedVisibility.Follow);
            Show();
            Assert.That(first.DestroyCount, Is.EqualTo(1));
            Assert.That(last.DestroyCount, Is.EqualTo(1));
            Assert.That(last.IsActive, Is.False);
            Assert.That(owned.Count, Is.Zero);
        }

        // 終わりかけに預けられたものも、この使用のものとして片付ける。
        [Test]
        public void UsageObjectTrackedWhileHidingIsDestroyedWithTheUse()
        {
            var late = new Thing();
            var target = new Thing { OnDisable = () => owned.Track(late, OwnedLifetime.Usage, OwnedVisibility.Follow) };
            Show();
            owned.Track(target, OwnedLifetime.Scope, OwnedVisibility.Follow);
            owned.EndUsage();
            Assert.That(late.DestroyCount, Is.EqualTo(1));
            Assert.That(owned.Count, Is.EqualTo(1));
        }

        [Test]
        public void FailureToDestroyOneObjectDoesNotLeakItOrTheOthers()
        {
            Show();
            var broken = new Thing { ThrowsOnDestroy = true };
            var other = new Thing();
            owned.Track(broken, OwnedLifetime.Usage, OwnedVisibility.Follow);
            owned.Track(other, OwnedLifetime.Usage, OwnedVisibility.Follow);
            Assert.That(() => owned.EndUsage(), Throws.TypeOf<AggregateException>());
            Assert.That(other.DestroyCount, Is.EqualTo(1));
            Assert.That(owned.Count, Is.Zero);
            Assert.That(() => owned.Track(new Thing(), OwnedLifetime.Usage, OwnedVisibility.Follow), Throws.InvalidOperationException, "使用は終わっている");
        }
    }
}
