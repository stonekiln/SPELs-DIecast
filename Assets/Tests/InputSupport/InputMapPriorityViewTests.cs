using DIecast.Events;
using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine;

namespace DIecast.Tests.InputSupport
{
    public class InputMapPriorityViewTests
    {
        [Test]
        public void MapsAreNotTheBackingListAndKeepTheOrder()
        {
            InputMapPriority priority = InputMapPriority.Create("Menu", "Gameplay");
            try
            {
                Assert.That(priority.Maps, Is.Not.InstanceOf<List<string>>());
                Assert.That(priority.Maps, Is.EqualTo(new[] { "Menu", "Gameplay" }));
                Assert.That(priority.RankOf("Menu"), Is.GreaterThan(priority.RankOf("Gameplay")));
            }
            finally { Object.DestroyImmediate(priority); }
        }
    }
}
