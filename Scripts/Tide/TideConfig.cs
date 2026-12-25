using System;

namespace Tidewick
{
    /// <summary>How long each phase of one tide lasts, in seconds.</summary>
    [Serializable]
    public class TideConfig
    {
        public float EbbSeconds = 120f;
        public float LowSeconds = 1080f;
        public float FloodSeconds = 240f;
        public float HighSeconds = 360f;

        public double CycleSeconds => (double)EbbSeconds + LowSeconds + FloodSeconds + HighSeconds;

        public TideConfig For(TideMode mode) => new TideConfig
        {
            EbbSeconds = EbbSeconds,
            LowSeconds = mode == TideMode.Brisk ? LowSeconds * 0.5f : LowSeconds,
            FloodSeconds = FloodSeconds,
            HighSeconds = HighSeconds
        };

        public float SecondsOf(TidePhase phase)
        {
            switch (phase)
            {
                case TidePhase.Ebb: return EbbSeconds;
                case TidePhase.LowWater: return LowSeconds;
                case TidePhase.Flood: return FloodSeconds;
                default: return HighSeconds;
            }
        }

        /// <summary>Seconds from the start of a cycle to the start of the phase.</summary>
        public double StartOf(TidePhase phase)
        {
            double start = 0;
            for (var p = TidePhase.Ebb; p < phase; p++) start += SecondsOf(p);
            return start;
        }
    }
}
