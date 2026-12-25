using UnityEngine;

namespace Tidewick
{
    /// <summary>
    /// How long ago the sea last covered each height. Worked out from the tide itself, so it is
    /// right after a phase jump and after loading a save.
    /// </summary>
    public static class Drying
    {
        /// <summary>Ground is fully dry this long after the sea leaves it.</summary>
        public const float SecondsToDry = 60f;

        /// <summary>1 under water or just uncovered, falling to 0 as the ground dries.</summary>
        public static float Wetness(float height, double secondsInCycle, TideConfig config, float ebbDepth)
        {
            float uncovered = SecondsUncovered(height, secondsInCycle, config, ebbDepth);
            return 1f - Mathf.Clamp01(uncovered / SecondsToDry);
        }

        /// <summary>Seconds since the sea fell below a height. 0 under water, infinity above high water.</summary>
        public static float SecondsUncovered(float height, double secondsInCycle, TideConfig config, float ebbDepth)
        {
            if (height > 0f) return float.PositiveInfinity;
            if (TideClock.Height(secondsInCycle, config, ebbDepth) >= height) return 0f;
            return (float)secondsInCycle - config.EbbSeconds * InverseSmoothStep(-height / ebbDepth);
        }

        static float InverseSmoothStep(float value) =>
            0.5f - Mathf.Sin(Mathf.Asin(1f - 2f * Mathf.Clamp01(value)) / 3f);
    }
}
