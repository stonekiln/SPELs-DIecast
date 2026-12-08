using DIecast.Events;
using NUnit.Framework;
using System;
using System.Linq;

namespace DIecast.Tests.InputSupport
{
    /// <summary>貸出の台帳。Unity にも Input System にも依存しない計算だけを確かめる。</summary>
    public class InputLeaseTableTests
    {
        [Test]
        public void SharedLeasesAreCountedPerMap()
        {
            var table = new InputLeaseTable();
            IDisposable first = table.Acquire("Gameplay");
            IDisposable second = table.Acquire("Gameplay");
            first.Dispose();
            Assert.That(table.IsActive("Gameplay"), Is.True, "1件が残る間は有効のまま");
            second.Dispose();
            Assert.That(table.IsActive("Gameplay"), Is.False);
        }

        [Test]
        public void DisposingTwiceDoesNotReleaseAnotherLease()
        {
            var table = new InputLeaseTable();
            IDisposable first = table.Acquire("Gameplay");
            table.Acquire("Gameplay");
            first.Dispose();
            first.Dispose();
            Assert.That(table.SharedCountOf("Gameplay"), Is.EqualTo(1));
        }

        [Test]
        public void ExclusiveSuspendsOthersAndKeepsTheirCounts()
        {
            var table = new InputLeaseTable();
            table.Acquire("Gameplay");
            IDisposable menu = table.Acquire("Menu", exclusive: true);

            Assert.That(table.ActiveMaps().ToArray(), Is.EqualTo(new[] { "Menu" }));
            Assert.That(table.IsActive("Gameplay"), Is.False);
            Assert.That(table.SharedCountOf("Gameplay"), Is.EqualTo(1), "一時停止は返却ではない");

            menu.Dispose();
            Assert.That(table.IsActive("Gameplay"), Is.True);
        }

        [Test]
        public void LatestExclusiveWinsAndPreviousReturnsOnRelease()
        {
            var table = new InputLeaseTable();
            IDisposable pause = table.Acquire("Pause", exclusive: true);
            IDisposable dialog = table.Acquire("Dialog", exclusive: true);
            Assert.That(table.ActiveMaps().ToArray(), Is.EqualTo(new[] { "Dialog" }));

            dialog.Dispose();
            Assert.That(table.ActiveMaps().ToArray(), Is.EqualTo(new[] { "Pause" }));
            pause.Dispose();
            Assert.That(table.ActiveMaps(), Is.Empty);
        }

        [Test]
        public void ExclusiveReleasedOutOfOrderKeepsTheOtherOne()
        {
            var table = new InputLeaseTable();
            IDisposable pause = table.Acquire("Pause", exclusive: true);
            table.Acquire("Dialog", exclusive: true);
            pause.Dispose();
            Assert.That(table.ActiveMaps().ToArray(), Is.EqualTo(new[] { "Dialog" }));
        }

        [Test]
        public void ChangedIsRaisedForEveryAcquireAndRelease()
        {
            var table = new InputLeaseTable();
            int changes = 0;
            table.Changed += () => changes++;
            table.Acquire("A").Dispose();
            Assert.That(changes, Is.EqualTo(2));
        }

        [Test]
        public void PriorityRanksFollowListOrder()
        {
            InputMapPriority priority = InputMapPriority.Create("Menu", "Gameplay");
            Assert.That(priority.RankOf("Menu"), Is.GreaterThan(priority.RankOf("Gameplay")));
            Assert.That(priority.RankOf("Gameplay"), Is.GreaterThan(priority.RankOf("Unlisted")));
            Assert.That(priority.RankOf("Unlisted"), Is.EqualTo(0));
            UnityEngine.Object.DestroyImmediate(priority);
        }
    }
}
