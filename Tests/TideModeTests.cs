using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Tidewick.Tests
{
    public class TideModeTests
    {
        readonly TideConfig _config = new TideConfig();

        TideClock At(TidePhase phase, double seconds = 1)
        {
            var clock = new TideClock(_config, 16f);
            if (phase != TidePhase.Ebb) clock.SkipTo(phase);
            clock.Advance(seconds);
            return clock;
        }

        [Test]
        public void ChangingMode_NeverMovesTheSea(
            [Values] TidePhase phase, [Values(1, 30, 100)] int seconds, [Values] TideMode from, [Values] TideMode to)
        {
            TideClock clock = At(phase, seconds);
            clock.SetMode(from);
            float before = clock.SeaHeight;
            TidePhase was = clock.Phase;
            clock.SetMode(to);
            Assert.AreEqual(before, clock.SeaHeight, 1e-3f);
            Assert.AreEqual(was, clock.Phase);
            Assert.GreaterOrEqual(clock.SecondsLeftInPhase, 0);
        }

        [Test]
        public void GentleTides_NeverComeBackBeforeTheKeeperDoes()
        {
            TideClock clock = At(TidePhase.LowWater);
            clock.KeeperIsOut = true;
            for (int i = 0; i < 100; i++) clock.Advance(100);
            Assert.AreEqual(TidePhase.LowWater, clock.Phase);
            Assert.AreEqual(TideClock.LastOfLow, clock.SecondsLeftInPhase, 1e-6, "long enough to walk home, and to hear the gulls");
            Assert.IsTrue(clock.WaitsForKeeper);
            clock.KeeperIsOut = false;
            clock.Advance(TideClock.LastOfLow - 1);
            Assert.AreEqual(TidePhase.LowWater, clock.Phase);
            clock.Advance(2);
            Assert.AreEqual(TidePhase.Flood, clock.Phase);
        }

        [Test]
        public void GentleTides_WaitAtOnce_WhenTheKeeperGoesOutAgainInTheLastMinutes()
        {
            TideClock clock = At(TidePhase.LowWater, _config.LowSeconds - 30);
            clock.KeeperIsOut = true;
            clock.Advance(600);
            Assert.AreEqual(30, clock.SecondsLeftInPhase, 1e-6, "It neither goes on nor back.");
        }

        [Test]
        public void WhoeverIsOut_GetsNoWarning_AndTheOtherTidesDoNotWait()
        {
            TideClock clock = At(TidePhase.LowWater);
            var warning = new FloodWarning(clock, 150);
            int near = 0;
            warning.TurnIsNear += () => near++;
            clock.KeeperIsOut = true;
            for (int i = 0; i < 3000; i++)
            {
                clock.Advance(1);
                warning.Update();
            }
            Assert.AreEqual(0, near);
            clock.SetMode(TideMode.Brisk);
            clock.Advance(clock.SecondsLeftInPhase + 1);
            Assert.AreNotEqual(TidePhase.LowWater, clock.Phase);
        }

        [TestCase(TidePhase.Ebb)]
        [TestCase(TidePhase.Flood)]
        [TestCase(TidePhase.HighWater)]
        public void OnlyLowWaterWaits(TidePhase phase)
        {
            TideClock clock = At(phase);
            clock.KeeperIsOut = true;
            clock.Advance(_config.SecondsOf(phase));
            Assert.AreNotEqual(phase, clock.Phase);
        }

        [Test]
        public void BriskTides_HalveOnlyLowWater()
        {
            TideConfig brisk = _config.For(TideMode.Brisk);
            Assert.AreEqual(_config.LowSeconds / 2f, brisk.LowSeconds);
            Assert.AreEqual(_config.EbbSeconds, brisk.EbbSeconds);
            Assert.AreEqual(_config.FloodSeconds, brisk.FloodSeconds);
            Assert.AreEqual(_config.HighSeconds, brisk.HighSeconds);
        }

        [Test]
        public void BriskTides_ChosenLateInALowWater_StillGiveAWarning()
        {
            TideClock clock = At(TidePhase.LowWater, _config.LowSeconds * 0.9);
            var warning = new FloodWarning(clock);
            int near = 0, turned = 0;
            warning.TurnIsNear += () => near++;
            warning.Turned += () => turned++;
            clock.SetMode(TideMode.Brisk);
            Assert.Greater(clock.SecondsLeftInPhase, 60);
            for (int i = 0; i < 200; i++)
            {
                clock.Advance(1);
                warning.Update();
                if (turned == 0 && clock.Phase == TidePhase.LowWater) continue;
                break;
            }
            Assert.AreEqual(1, near);
            Assert.AreEqual(1, turned);
        }

        [Test]
        public void BellTides_WaitForTheBell_WithoutAnEarlyWarning()
        {
            TideClock clock = At(TidePhase.LowWater);
            clock.SetMode(TideMode.Bell);
            var warning = new FloodWarning(clock);
            int near = 0, turned = 0;
            warning.TurnIsNear += () => near++;
            warning.Turned += () => turned++;
            for (int i = 0; i < 5000; i++)
            {
                clock.Advance(1);
                warning.Update();
            }
            Assert.AreEqual(TidePhase.LowWater, clock.Phase);
            Assert.AreEqual(-16f, clock.SeaHeight, 1e-3f);
            Assert.AreEqual(0, near + turned);

            Assert.IsTrue(clock.RingBell());
            Assert.AreEqual(TidePhase.Flood, clock.Phase);
            Assert.AreEqual(1, turned);
            Assert.AreEqual(_config.FloodSeconds, clock.SecondsLeftInPhase, 1e-3);
            Assert.IsFalse(clock.RingBell(), "Only once.");
            clock.Advance(_config.FloodSeconds + _config.HighSeconds + 1);
            Assert.AreEqual(TidePhase.Ebb, clock.Phase);
        }

        [Test]
        public void BellRungEarly_KeepsTheSeaContinuous()
        {
            TideClock clock = At(TidePhase.LowWater, 20);
            clock.SetMode(TideMode.Bell);
            float low = clock.SeaHeight;
            clock.RingBell();
            Assert.AreEqual(low, clock.SeaHeight, 1e-3f);
            clock.Advance(1);
            Assert.AreEqual(low, clock.SeaHeight, 0.3f);
        }

        [Test]
        public void LeavingBellTides_LetsTheSeaTurnByItself()
        {
            TideClock clock = At(TidePhase.LowWater);
            clock.SetMode(TideMode.Bell);
            clock.Advance(4000);
            clock.SetMode(TideMode.Gentle);
            Assert.Greater(clock.SecondsLeftInPhase, 60);
            clock.Advance(clock.SecondsLeftInPhase + 1);
            Assert.AreEqual(TidePhase.Flood, clock.Phase);
        }
    }

    public class MusicMixTests
    {
        static float Loud(MusicLayer layer, TidePhase phase, float level, double turns = 0.1, SeaZone zone = SeaZone.Land) => MusicMix.Volume(layer, phase, level, turns, zone);

        [Test]
        public void PlaysOnceThrough_AndThenLeavesTheShoreToTheSea([Values] TidePhase phase)
        {
            foreach (double plays in new[] { 0.0, 0.99, 1.5, 2.4, 3.0 }) Assert.Greater(Loud(MusicLayer.Piano, phase, 0f, plays), 0f, $"{plays}");
            foreach (double rests in new[] { 1.0, 1.49, 2.5, 2.9 })
                foreach (MusicLayer layer in System.Enum.GetValues(typeof(MusicLayer)))
                    Assert.AreEqual(0f, MusicMix.Volume(layer, phase, 1f, rests, SeaZone.Churn, true, 0f, 0.5f), $"{layer} at {rests}");
        }

        [Test]
        public void IsAlwaysQuiet()
        {
            foreach (MusicLayer layer in System.Enum.GetValues(typeof(MusicLayer)))
                foreach (SeaZone zone in System.Enum.GetValues(typeof(SeaZone)))
                    foreach (TidePhase phase in System.Enum.GetValues(typeof(TidePhase)))
                        if (layer != MusicLayer.Echo) Assert.LessOrEqual(MusicMix.Volume(layer, phase, 1f, 0.1, zone, true), 0.3f, $"{layer}");
        }

        [Test]
        public void GrowsWarmerAsTheSeaRises_WithoutAJump()
        {
            float before = 0f;
            for (float level = 0f; level <= 1f; level += 0.05f)
            {
                float now = Loud(MusicLayer.Strings, TidePhase.Flood, level) + Loud(MusicLayer.Full, TidePhase.Flood, level);
                Assert.GreaterOrEqual(now, before);
                if (level > 0f) Assert.Less(now - before, 0.05f);
                before = now;
            }
            Assert.Greater(Loud(MusicLayer.Full, TidePhase.HighWater, 1f), 0f);
            Assert.AreEqual(0f, Loud(MusicLayer.Full, TidePhase.Flood, 0.3f));
        }

        [Test]
        public void EachZone_AddsOnlyItsOwnLayer()
        {
            Assert.Greater(Loud(MusicLayer.Churn, TidePhase.LowWater, 0f, zone: SeaZone.Churn), 0f);
            Assert.AreEqual(0f, Loud(MusicLayer.Kelp, TidePhase.LowWater, 0f, zone: SeaZone.Churn));
            Assert.Greater(Loud(MusicLayer.Kelp, TidePhase.LowWater, 0f, zone: SeaZone.KelpTerraces), 0f);
        }

        /// <summary>The paper tells the keeper to sit down by the boat until the sea is in. It would never come in otherwise.</summary>
        [Test]
        public void WhoeverSitsBesideABoat_IsAshore()
        {
            var world = new WorldShape();
            foreach (Vector2 boat in WorldShape.Isles.Select(isle => isle.Mooring).Append(IslandShape.Mooring))
                for (int turn = 0; turn < 360; turn += 30)
                {
                    Vector2 seat = boat + IslandShape.Spot(turn, 5f);
                    Assert.IsTrue(SeaPatience.IsBeach(world.HeightAt(seat)), $"The sea waits for somebody at {seat}, beside the boat.");
                }
        }

        [Test]
        public void TheRoadsAreNotTheBeach()
        {
            var world = new WorldShape();
            foreach (Isle isle in WorldShape.Isles)
                for (float along = 170f; along < isle.Distance - 130f; along += 10f)
                    Assert.IsFalse(SeaPatience.IsBeach(world.HeightAt(isle.OnPath(along))), $"{isle.Name}, {along} m along the road");
        }
    }
}
