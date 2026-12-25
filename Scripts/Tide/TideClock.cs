using System;
using UnityEngine;

namespace Tidewick
{
    /// <summary>
    /// The only source of sea height. Height is a pure function of time and ebb depth.
    /// High water is 0; the sea falls to minus the ebb depth.
    /// </summary>
    public class TideClock
    {
        /// <summary>A change of mode leaves at least this much low water, so that its warning still comes.</summary>
        const double ShortestLowLeft = 75;

        /// <summary>The last part of a Gentle low water. It only passes while the keeper is ashore.</summary>
        public const double LastOfLow = 180;

        readonly TideConfig _usual;
        TideConfig _config;
        double _cycleStart;
        double _linger, _lingerFrom;

        public TideClock(TideConfig config, float ebbDepth)
        {
            _config = _usual = config ?? throw new ArgumentNullException(nameof(config));
            for (var p = TidePhase.Ebb; p <= TidePhase.HighWater; p++)
                if (!(config.SecondsOf(p) > 0f))
                    throw new ArgumentException($"{p} must last longer than 0 seconds.", nameof(config));

            CheckDepth(ebbDepth);
            EbbDepth = TargetEbbDepth = ebbDepth;
        }

        /// <summary>Continues a saved tide. Does not raise PhaseStarted for the phase it starts in.</summary>
        public TideClock(TideConfig config, float ebbDepth, float targetEbbDepth, double time) : this(config, ebbDepth)
        {
            if (!(time >= 0) || double.IsInfinity(time)) throw new ArgumentOutOfRangeException(nameof(time));
            CheckDepth(targetEbbDepth);
            TargetEbbDepth = targetEbbDepth;
            Cycle = (int)(time / config.CycleSeconds);
            _cycleStart = Cycle * config.CycleSeconds;
            Time = time;
            while (Phase < TidePhase.HighWater && time >= PhaseEnd) Phase++;
        }

        /// <summary>Continues a saved tide from its place in a phase, whatever the mode was.</summary>
        public TideClock(TideConfig config, TideMode mode, float ebbDepth, float targetEbbDepth, int cycle, TidePhase phase, double secondsInPhase,
            double linger = 0, double lingerFrom = 0) : this(config, ebbDepth)
        {
            CheckDepth(targetEbbDepth);
            TargetEbbDepth = targetEbbDepth;
            Mode = mode;
            _config = config.For(mode);
            Cycle = Math.Max(0, cycle);
            Phase = phase;
            _cycleStart = Cycle * _config.CycleSeconds;
            if (phase == TidePhase.LowWater && linger > 0)
            {
                _linger = linger;
                _lingerFrom = Math.Max(0, Math.Min(lingerFrom, _config.LowSeconds));
            }
            double longest = _config.SecondsOf(phase) + _linger;
            Time = _cycleStart + _config.StartOf(phase) + (secondsInPhase >= 0 ? Math.Min(secondsInPhase, longest) : 0);
        }

        /// <summary>Raised at each phase boundary, after Phase and Time have moved to it.</summary>
        public event Action<TidePhase> PhaseStarted;

        public TideConfig Config => _config;
        public double Time { get; private set; }

        /// <summary>The place in the day. While the sea stays away for longer, the day goes slower too.</summary>
        public double SecondsInCycle
        {
            get
            {
                double seconds = Time - _cycleStart, past = SecondsInPhase - _lingerFrom;
                if (_linger <= 0 || past <= 0) return seconds;
                double left = Math.Max(1, _config.LowSeconds - _lingerFrom);
                return seconds - past + past * left / (left + _linger);
            }
        }

        public int Cycle { get; private set; }
        public TidePhase Phase { get; private set; } = TidePhase.Ebb;
        public float SeaHeight => Phase == TidePhase.LowWater ? -EbbDepth : Height(Time - _cycleStart, _config, EbbDepth);
        public double SecondsLeftInPhase => PhaseEnd - Time;
        public double SecondsInPhase => Time - _cycleStart - _config.StartOf(Phase);

        /// <summary>How much longer this low water lasts than usual, and since when. Both are for saving.</summary>
        public double LongerLow => _linger;
        public double LongerSince => _lingerFrom;
        public TideMode Mode { get; private set; }

        /// <summary>The sea will not turn until RingBell.</summary>
        public bool WaitsForBell => Mode == TideMode.Bell && Phase == TidePhase.LowWater;

        /// <summary>The keeper is out on the seabed. In Gentle Tides the sea does not come back before they do.</summary>
        public bool KeeperIsOut { get; set; }

        /// <summary>However long the keeper takes, the sea stays away.</summary>
        public bool WaitsForKeeper => KeeperIsOut && Mode == TideMode.Gentle && Phase == TidePhase.LowWater;

        /// <summary>How far the sea falls in the current tide.</summary>
        public float EbbDepth { get; private set; }

        /// <summary>The ebb depth that applies from the next high water.</summary>
        public float TargetEbbDepth { get; private set; }

        double PhaseEnd => _cycleStart + _config.StartOf(Phase) + _config.SecondsOf(Phase) + _linger;

        public static float Height(double time, TideConfig c, float ebbDepth)
        {
            float t = (float)(time % c.CycleSeconds);

            if (t < c.EbbSeconds)
                return -ebbDepth * Mathf.SmoothStep(0f, 1f, t / c.EbbSeconds);
            t -= c.EbbSeconds;

            if (t < c.LowSeconds) return -ebbDepth;
            t -= c.LowSeconds;

            if (t < c.FloodSeconds)
                return -ebbDepth * (1f - Mathf.SmoothStep(0f, 1f, t / c.FloodSeconds));

            return 0f;
        }

        /// <summary>Moves time forward, raising every phase boundary it crosses in order.</summary>
        public void Advance(double seconds)
        {
            if (!(seconds >= 0) || double.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds), "Tide time only moves forward.");

            double target = Time + seconds;
            while (true)
            {
                if (WaitsForKeeper) target = Math.Min(target, Math.Max(Time, PhaseEnd - Math.Min(LastOfLow, _config.LowSeconds / 2)));
                if (target < PhaseEnd) break;
                if (WaitsForBell)
                {
                    Time = PhaseEnd;
                    return;
                }
                EnterNextPhase();
            }
            Time = target;
        }

        /// <summary>Turns the sea in Bell Tides. False when it is not waiting.</summary>
        public bool RingBell()
        {
            if (!WaitsForBell) return false;
            EnterNextPhase();
            return true;
        }

        /// <summary>The sea stays away for longer. Only at low water, and only once in each tide.</summary>
        public bool StayAway(double seconds)
        {
            if (Phase != TidePhase.LowWater || WaitsForBell || _linger > 0 || !(seconds > 0) || double.IsInfinity(seconds)) return false;
            _lingerFrom = Math.Min(SecondsInPhase, _config.LowSeconds);
            _linger = seconds;
            return true;
        }

        /// <summary>Changes the lengths of the phases. The sea stays exactly where it is.</summary>
        public void SetMode(TideMode mode)
        {
            if (mode == Mode) return;
            double elapsed = SecondsInPhase;
            Mode = mode;
            _config = _usual.For(mode);
            if (Phase == TidePhase.LowWater) elapsed = Math.Min(elapsed, Math.Max(0, _config.LowSeconds - ShortestLowLeft));
            _cycleStart = Time - _config.StartOf(Phase) - elapsed;
            _lingerFrom = Math.Min(_lingerFrom, elapsed);
        }

        /// <summary>Moves forward to the next start of the phase, never backwards.</summary>
        public void SkipTo(TidePhase phase)
        {
            do EnterNextPhase();
            while (Phase != phase);
        }

        /// <summary>Sets the ebb depth now at high water, otherwise when high water next begins.</summary>
        public void SetEbbDepth(float depth)
        {
            CheckDepth(depth);
            TargetEbbDepth = depth;
            if (Phase == TidePhase.HighWater) EbbDepth = depth;
        }

        void EnterNextPhase()
        {
            Time = PhaseEnd;
            // The rest of the day starts later by as long as the sea stayed away.
            _cycleStart += _linger;
            _linger = _lingerFrom = 0;
            if (Phase == TidePhase.HighWater)
            {
                _cycleStart = Time;
                Cycle++;
                Phase = TidePhase.Ebb;
            }
            else
            {
                Phase++;
                if (Phase == TidePhase.HighWater) EbbDepth = TargetEbbDepth;
            }

            PhaseStarted?.Invoke(Phase);
        }

        static void CheckDepth(float depth)
        {
            if (!(depth >= 0f) || float.IsInfinity(depth))
                throw new ArgumentOutOfRangeException(nameof(depth), "Ebb depth cannot be negative.");
        }
    }
}
