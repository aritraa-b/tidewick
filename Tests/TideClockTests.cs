using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Tidewick.Tests
{
    public class TideClockTests
    {
        const float Depth = 16f;
        const double Cycle = 1800;

        static TideClock NewClock(float depth = Depth) => new TideClock(new TideConfig(), depth);

        [Test]
        public void DefaultCycle_LastsHalfAnHour() =>
            Assert.AreEqual(Cycle, new TideConfig().CycleSeconds);

        [TestCase(0, TidePhase.Ebb, 0f)]
        [TestCase(120, TidePhase.LowWater, -Depth)]
        [TestCase(1200, TidePhase.Flood, -Depth)]
        [TestCase(1440, TidePhase.HighWater, 0f)]
        [TestCase(1800, TidePhase.Ebb, 0f)]
        public void Boundary_StartsPhaseAtExpectedHeight(double time, TidePhase phase, float height)
        {
            TideClock clock = NewClock();
            clock.Advance(time);
            Assert.AreEqual(phase, clock.Phase);
            Assert.AreEqual(height, clock.SeaHeight, 1e-4f);
        }

        [TestCase(120, TidePhase.Ebb)]
        [TestCase(1200, TidePhase.LowWater)]
        [TestCase(1440, TidePhase.Flood)]
        [TestCase(1800, TidePhase.HighWater)]
        public void JustBeforeBoundary_KeepsEarlierPhase(double boundary, TidePhase phase)
        {
            TideClock clock = NewClock();
            clock.Advance(boundary - 0.001);
            Assert.AreEqual(phase, clock.Phase);
            Assert.AreEqual(0.001, clock.SecondsLeftInPhase, 1e-6);
        }

        [TestCase(60, -8f)]
        [TestCase(1320, -8f)]
        public void HalfwayThroughEbbAndFlood_SeaIsHalfway(double time, float height) =>
            Assert.AreEqual(height, TideClock.Height(time, new TideConfig(), Depth), 1e-4f);

        [Test]
        public void Height_IsContinuousAcrossFullCycleAndWrap()
        {
            const double step = 0.02;
            // The steepest point is the middle of the ebb: 1.5 x depth / ebb seconds.
            const float largestStep = 1.5f * Depth / 120f * (float)step + 1e-4f;

            TideClock clock = NewClock();
            float previous = clock.SeaHeight;
            while (clock.Time < Cycle + 60)
            {
                clock.Advance(step);
                float height = clock.SeaHeight;
                Assert.LessOrEqual(Math.Abs(height - previous), largestStep, $"Jump at {clock.Time:0.00} s");
                Assert.That(height, Is.InRange(-Depth, 0f));
                previous = height;
            }
        }

        [Test]
        public void SmallSteps_RaiseEachPhaseOnceInOrder()
        {
            TideClock clock = NewClock();
            var phases = new List<TidePhase>();
            clock.PhaseStarted += phases.Add;
            for (int i = 0; i < 3600; i++) clock.Advance(0.5);
            CollectionAssert.AreEqual(
                new[] { TidePhase.LowWater, TidePhase.Flood, TidePhase.HighWater, TidePhase.Ebb }, phases);
        }

        [Test]
        public void OneLargeStep_RaisesEveryBoundaryItCrosses()
        {
            TideClock clock = NewClock();
            var events = new List<(TidePhase, double)>();
            clock.PhaseStarted += phase => events.Add((phase, clock.Time));
            clock.Advance(Cycle + 130);
            CollectionAssert.AreEqual(new[]
            {
                (TidePhase.LowWater, 120.0), (TidePhase.Flood, 1200.0), (TidePhase.HighWater, 1440.0),
                (TidePhase.Ebb, 1800.0), (TidePhase.LowWater, 1920.0)
            }, events);
            Assert.AreEqual(1, clock.Cycle);
            Assert.AreEqual(Cycle + 130, clock.Time);
        }

        [TestCase(0)]
        [TestCase(300)]
        [TestCase(700)]
        public void EbbDepthSetBeforeHighWater_WaitsForHighWater(double time)
        {
            TideClock clock = NewClock();
            clock.Advance(time);
            float before = clock.SeaHeight;
            clock.SetEbbDepth(8f);
            Assert.AreEqual(before, clock.SeaHeight);
            Assert.AreEqual(Depth, clock.EbbDepth);

            clock.SkipTo(TidePhase.HighWater);
            Assert.AreEqual(8f, clock.EbbDepth);
            Assert.AreEqual(0f, clock.SeaHeight);

            clock.SkipTo(TidePhase.LowWater);
            Assert.AreEqual(-8f, clock.SeaHeight, 1e-4f);
        }

        [Test]
        public void EbbDepthSetDuringHighWater_AppliesWithoutMovingTheSea()
        {
            TideClock clock = NewClock();
            clock.Advance(1500);
            clock.SetEbbDepth(8f);
            Assert.AreEqual(8f, clock.EbbDepth);
            Assert.AreEqual(0f, clock.SeaHeight);
        }

        [Test]
        public void SkipTo_CurrentPhase_GoesToTheNextTide()
        {
            TideClock clock = NewClock();
            clock.Advance(200);
            clock.SkipTo(TidePhase.LowWater);
            Assert.AreEqual(Cycle + 120, clock.Time);
            Assert.AreEqual(1, clock.Cycle);
        }

        [Test]
        public void InvalidInput_IsRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => NewClock().Advance(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => NewClock().Advance(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => NewClock().SetEbbDepth(-1f));
            Assert.Throws<ArgumentException>(() => new TideClock(new TideConfig { LowSeconds = 0f }, Depth));
        }
    }
}
