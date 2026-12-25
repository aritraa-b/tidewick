using UnityEngine;

namespace Tidewick
{
    /// <summary>How the sea sounds from each side. It is always there, like breath, and nearer water is nearer to the ear.</summary>
    public static class SeaMix
    {
        /// <summary>Waves that break further away than this are part of the hush.</summary>
        public const float WavesReach = 95f;

        /// <summary>Out on the seabed the sea is a whisper behind the horizon, but it never falls silent.</summary>
        const float Farthest = 0.5f, HalfWay = 38f;
        const float InTheHouse = 0.55f, ComesHome = 1.1f, BehindTheEar = 1400f, BeforeTheEar = 3600f;
        const float WaveOften = 9f, WaveSeldom = 20f;

        /// <param name="away">Metres to the water on this side.</param>
        public static float Side(float away, TidePhase phase, bool isIn)
        {
            float loud = Farthest + (1f - Farthest) * Mathf.Exp(-Mathf.Max(0f, away) / HalfWay);
            if (phase == TidePhase.Flood) loud *= ComesHome;
            return isIn ? loud * InTheHouse : loud;
        }

        /// <summary>What is behind somebody sounds a little darker. This is how ears know.</summary>
        /// <param name="ahead">1 straight ahead, -1 behind.</param>
        public static float Highest(float ahead) => Mathf.Lerp(BehindTheEar, BeforeTheEar, Mathf.SmoothStep(0f, 1f, 0.5f + 0.5f * ahead));

        /// <summary>Seconds from one wave to the next.</summary>
        /// <param name="chance">From 0 to 1.</param>
        public static float NextWave(float chance) => Mathf.Lerp(WaveOften, WaveSeldom, chance);
    }
}
