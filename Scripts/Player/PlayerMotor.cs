using System;

namespace Tidewick
{
    public enum PlayerMode
    {
        OnFoot,
        Swimming,
        Drifting,
        Aboard,
        Climbing,
        Resting
    }

    /// <summary>Decides whether the keeper walks, swims or drifts home, and how fast they may move.</summary>
    public class PlayerMotor
    {
        const float LevelEnough = 0.93f, WetSeat = 0.05f;

        readonly KeeperSettings _settings;
        float _secondsInDeepWater;

        public PlayerMotor(KeeperSettings settings) =>
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));

        /// <summary>The sea will soon lift the keeper and carry them home.</summary>
        public bool InDeepWater => _secondsInDeepWater > 0f;

        /// <summary>Raised once when deep water catches the keeper.</summary>
        public event Action Caught;

        public PlayerMode Mode { get; private set; } = PlayerMode.OnFoot;

        /// <param name="submersion">How far the feet are below the sea surface.</param>
        /// <param name="waterDepth">Sea surface to the ground below. Infinity when there is no ground.</param>
        public void Update(float seconds, float submersion, float waterDepth)
        {
            if (Mode == PlayerMode.Aboard || Mode == PlayerMode.Resting) return;

            // The sea lifts a climber off the rope.
            if (Mode == PlayerMode.Climbing && submersion < _settings.SwimDepth) return;

            if ((Mode == PlayerMode.OnFoot || Mode == PlayerMode.Climbing) && submersion >= _settings.SwimDepth)
                Mode = PlayerMode.Swimming;
            else if (Mode == PlayerMode.Swimming && waterDepth < _settings.StandDepth)
                Mode = PlayerMode.OnFoot;

            bool deep = Mode == PlayerMode.Swimming && waterDepth > _settings.DeepDepth;
            _secondsInDeepWater = deep ? _secondsInDeepWater + seconds : 0f;
            if (_secondsInDeepWater < _settings.SecondsUntilCaught) return;

            _secondsInDeepWater = 0f;
            Mode = PlayerMode.Drifting;
            Caught?.Invoke();
        }

        public float Speed(bool jog)
        {
            switch (Mode)
            {
                case PlayerMode.OnFoot: return jog ? _settings.JogSpeed : _settings.WalkSpeed;
                case PlayerMode.Swimming: return _settings.SwimSpeed;
                default: return 0f;
            }
        }

        /// <summary>Sits the keeper in the boat, where deep water cannot catch them.</summary>
        public void Sit()
        {
            _secondsInDeepWater = 0f;
            Mode = PlayerMode.Aboard;
        }

        public void Climb()
        {
            _secondsInDeepWater = 0f;
            Mode = PlayerMode.Climbing;
        }

        /// <summary>Nobody sits down in water, or on a slope that they would slide off.</summary>
        /// <param name="submersion">How far the ground is below the sea surface.</param>
        /// <param name="up">How much the ground faces up, from 0 to 1.</param>
        public static bool CanSitOn(float submersion, float up) => submersion < 0f && up > LevelEnough;

        /// <summary>The sea has reached somebody who sits on the ground.</summary>
        public static bool GetsWet(float submersion) => submersion > WetSeat;

        /// <summary>Sits, kneels or lies down somewhere dry.</summary>
        public void Rest()
        {
            _secondsInDeepWater = 0f;
            Mode = PlayerMode.Resting;
        }

        public void StandUp() => Mode = PlayerMode.OnFoot;

        /// <summary>Puts the keeper back on their feet at the lighthouse.</summary>
        public void ArriveHome() => Mode = PlayerMode.OnFoot;
    }
}
