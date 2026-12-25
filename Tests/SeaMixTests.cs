using NUnit.Framework;

namespace Tidewick.Tests
{
    public class SeaMixTests
    {
        [Test]
        public void TheSeaIsAlwaysThere_AndLouderWhereItIsNear()
        {
            Assert.Greater(SeaMix.Side(1000f, TidePhase.LowWater, false), 0.25f);
            Assert.AreEqual(1f, SeaMix.Side(0f, TidePhase.HighWater, false), 0.01f);
            for (float far = 0f; far < 200f; far += 10f)
                Assert.Greater(SeaMix.Side(far, TidePhase.Ebb, false), SeaMix.Side(far + 10f, TidePhase.Ebb, false));
        }

        [Test]
        public void ItIsQuieterInTheHouse_AndALittleFullerOnItsWayHome()
        {
            float usual = SeaMix.Side(40f, TidePhase.HighWater, false);
            Assert.Less(SeaMix.Side(40f, TidePhase.HighWater, true), 0.7f * usual);
            Assert.That(SeaMix.Side(40f, TidePhase.Flood, false) / usual, Is.InRange(1.02f, 1.2f), "Never a roar.");
        }

        [Test]
        public void WhatIsBehind_SoundsDarker()
        {
            Assert.Greater(SeaMix.Highest(1f), SeaMix.Highest(0f));
            Assert.Greater(SeaMix.Highest(0f), SeaMix.Highest(-1f));
        }

        [Test]
        public void WavesTakeTheirTime()
        {
            Assert.GreaterOrEqual(SeaMix.NextWave(0f), 8f);
            Assert.LessOrEqual(SeaMix.NextWave(1f), 25f);
        }
    }
}
