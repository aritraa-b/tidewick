using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Tidewick.Tests
{
    /// <summary>How Moti finds a way to where the keeper wants to go.</summary>
    public class WayFinderTests
    {
        /// <summary>Ground that a test makes up.</summary>
        class Ground : IWayGround
        {
            public Func<Vector2, float?> Height = _ => 0f;
            public Func<Vector3, Vector3, bool> Open = (_, _) => true;

            public bool TryStand(Vector2 at, float from, out float height)
            {
                float? found = Height(at);
                height = found ?? 0f;
                return found != null;
            }

            public bool IsOpen(Vector3 from, Vector3 to) => Open(from, to);
        }

        static WayFinder Find(Vector3 to, Ground ground)
        {
            var finder = new WayFinder(Vector3.zero, to, ground);
            for (int i = 0; i < 400 && !finder.Search(60); i++) { }
            Assert.IsTrue(finder.IsOver);
            return finder;
        }

        [Test]
        public void GoesStraight_WhereNothingIsInTheWay()
        {
            WayFinder finder = Find(new Vector3(0f, 0f, 30f), new Ground());
            Assert.IsTrue(finder.Arrives);
            Assert.IsTrue(finder.Way.All(at => Mathf.Abs(at.x) < 0.1f));
            Assert.Less(finder.Way.Count, 12, "A straight run needs few points.");
        }

        /// <summary>A bank 2 m high, with a gentle place some way off.</summary>
        static Ground Bank(float gentleFrom) => new Ground { Height = at => 2f * Mathf.Clamp01((at.y - 5f) / (at.x > gentleFrom ? 8f : 2.4f)) };

        [Test]
        public void TakesTheGentleWayUp_WhenThereIsOne()
        {
            WayFinder finder = Find(new Vector3(0f, 2f, 20f), Bank(10f));
            Assert.IsTrue(finder.Arrives);
            Assert.IsTrue(finder.Way.Any(at => at.x > 9.9f));
            finder = Find(new Vector3(0f, 2f, 20f), Bank(500f));
            Assert.IsTrue(finder.Arrives, "Otherwise the steep one has to do.");
            Assert.IsTrue(finder.Way.All(at => Mathf.Abs(at.x) < 5f));
        }

        [Test]
        public void KeepsAwayFromAnEdge()
        {
            // The shortest way runs right along the top of a bank.
            WayFinder finder = Find(new Vector3(30f, 0f, 0f), new Ground { Height = at => at.y < -0.5f ? -1.2f : 0f });
            Assert.IsTrue(finder.Arrives);
            Assert.IsTrue(finder.Way.Where(at => at.x > 3f && at.x < 27f).All(at => at.z > 0.9f));
        }

        [Test]
        public void GoesRoundAWall()
        {
            // The wall is 21 m wide, and open only at its right end.
            var ground = new Ground { Height = at => at.y > 9.5f && at.y < 10.5f && at.x > -20f && at.x < 8f ? (float?)null : 0f };
            WayFinder finder = Find(new Vector3(0f, 0f, 20f), ground);
            Assert.IsTrue(finder.Arrives);
            Assert.IsTrue(finder.Way.Any(at => at.x >= 7.9f));
        }

        [Test]
        public void DoesNotClimbACliff_ButTakesTheSlopeBesideIt()
        {
            // A step of 6 m, with a ramp at x = 10 to 13.
            var ground = new Ground { Height = at => at.x is > 9.5f and < 13.5f ? Mathf.Clamp((at.y - 5f) * 0.6f, 0f, 6f) : at.y > 14.5f ? 6f : 0f };
            WayFinder finder = Find(new Vector3(0f, 6f, 25f), ground);
            Assert.IsTrue(finder.Arrives);
            Assert.IsTrue(finder.Way.Any(at => at.x > 9.5f));
        }

        [Test]
        public void LeadsAsNearAsItCan_WhenThereIsNoWay()
        {
            var ground = new Ground { Height = at => at.magnitude < 12f ? 0f : (float?)null };
            WayFinder finder = Find(new Vector3(0f, 0f, 40f), ground);
            Assert.IsFalse(finder.Arrives);
            Assert.Greater(finder.Way.Last().z, 10f);
        }

        [Test]
        public void DoesNotWalkThroughAClosedDoor()
        {
            var ground = new Ground { Open = (from, to) => !(from.z <= 5f && to.z > 5f && Mathf.Abs(from.x) < 6f) };
            WayFinder finder = Find(new Vector3(0f, 0f, 12f), ground);
            Assert.IsTrue(finder.Arrives);
            Assert.IsTrue(finder.Way.Any(at => Mathf.Abs(at.x) >= 5.9f));
        }

        // --- Roads -------------------------------------------------------------------------------

        /// <summary>Goes part by part, as Moti does.</summary>
        static Vector2[] Trip(Vector2 from, Vector2 goal)
        {
            var parts = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i < 80 && Vector2.Distance(from, goal) > 1f; i++) parts.Add(from = Roads.NextPart(from, goal));
            return parts.ToArray();
        }

        [Test]
        public void EveryLongWay_ArrivesInShortParts_AlongTheRoads()
        {
            Vector2 door = new Vector2(76f, 54f);
            foreach (Isle isle in WorldShape.Isles)
                foreach ((Vector2 from, Vector2 to) in new[] { (door, isle.OnPath(420f, 12f)), (isle.OnPath(500f), door), (isle.OnPath(300f), WorldShape.Isles.First(other => other != isle).OnPath(300f)) })
                {
                    Vector2[] parts = Trip(from, to);
                    Assert.Less(Vector2.Distance(parts.Last(), to), 1f, $"{isle.Name}: {from} to {to}");
                    Vector2 last = from;
                    foreach (Vector2 part in parts)
                    {
                        // Over the island itself a part may be longer.
                        if (last.magnitude > 115f && part.magnitude > 115f) Assert.Less(Vector2.Distance(last, part), 80f, $"{isle.Name}: {last} to {part}");
                        last = part;
                    }
                }
        }
    }
}
