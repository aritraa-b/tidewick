using System;

namespace Tidewick
{
    /// <summary>
    /// Times the flood warnings: one shortly before the turn, and the bell at the turn.
    /// Each happens once per tide.
    /// </summary>
    public class FloodWarning
    {
        readonly TideClock _clock;
        readonly double _leadSeconds;
        int _warnedCycle = -1;

        public FloodWarning(TideClock clock, double leadSeconds = 90)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _leadSeconds = leadSeconds;
            _clock.PhaseStarted += OnPhaseStarted;
        }

        /// <summary>The sea will turn soon: birds lift off and the wind drops.</summary>
        public event Action TurnIsNear;

        /// <summary>The sea has turned: the bell rings and the beam points home.</summary>
        public event Action Turned;

        /// <summary>Call after the clock has moved.</summary>
        public void Update()
        {
            if (_clock.WaitsForBell || _clock.Phase != TidePhase.LowWater) return;
            // The sea may have been asked to stay away for longer. Then it turns later, with a new warning.
            if (_clock.SecondsLeftInPhase > _leadSeconds) _warnedCycle = -1;
            else if (_warnedCycle != _clock.Cycle) Warn();
        }

        void Warn()
        {
            _warnedCycle = _clock.Cycle;
            TurnIsNear?.Invoke();
        }

        void OnPhaseStarted(TidePhase phase)
        {
            if (phase == TidePhase.Flood) Turned?.Invoke();
        }
    }
}
