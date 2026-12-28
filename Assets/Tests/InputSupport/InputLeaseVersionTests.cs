using DIecast.Events;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

namespace DIecast.Tests.InputSupport
{
    /// <summary>有効な Map の集合が変わったのに版が増えないと、Map の切り替えが起きなくなる。</summary>
    public class InputLeaseVersionTests
    {
        [Test]
        public void SecondSharedLeaseNotifiesButKeepsTheVersion()
        {
            var table = new InputLeaseTable();
            int notified = 0;
            table.Changed += () => notified++;
            table.Acquire("Gameplay");
            int version = table.ActiveVersion;
            table.Acquire("Gameplay").Dispose();
            Assert.That(table.ActiveVersion, Is.EqualTo(version));
            Assert.That(notified, Is.EqualTo(3), "公開の通知は、件数だけの変化でも従来どおり届く");
        }

        [Test]
        public void VersionChangesWheneverTheActiveMapsChange([Range(0, 19)] int seed)
        {
            var random = new Random(seed);
            var table = new InputLeaseTable();
            var leases = new List<IDisposable>();
            string[] names = { "A", "B", "C" };
            string active = "";
            int version = table.ActiveVersion;
            for (int step = 0; step < 500; step++)
            {
                if (leases.Count == 0 || random.Next(2) == 0) leases.Add(table.Acquire(names[random.Next(names.Length)], exclusive: random.Next(3) == 0));
                else
                {
                    int index = random.Next(leases.Count);
                    leases[index].Dispose();
                    leases.RemoveAt(index);
                }
                string current = string.Join(",", table.ActiveMaps().OrderBy(name => name));
                if (current != active) Assert.That(table.ActiveVersion, Is.Not.EqualTo(version), "step " + step + ": " + active + " -> " + current);
                active = current;
                version = table.ActiveVersion;
            }
        }
    }
}
