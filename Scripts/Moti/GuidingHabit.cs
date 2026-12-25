using UnityEngine;

namespace Tidewick
{
    /// <summary>
    /// When Moti sets out by themself to show the keeper what comes next. Always, in the end, but never like somebody who
    /// pulls at a sleeve: whoever stops or walks elsewhere has company first, and is shown the way again later.
    /// </summary>
    public class GuidingHabit
    {
        /// <summary>Nearer than this nobody needs a dog to find the place.</summary>
        public const float AtHand = 9f;

        const float SoonSeconds = 1.5f, FreeSeconds = 40f, AgainSeconds = 5f;
        /// <summary>The keeper walks on for as many metres before Moti offers the same way again.</summary>
        const float WalksOn = 5f;

        string _step;
        float _pause;
        bool _led;
        Vector3? _stoppedAt;

        /// <summary>The keeper would rather have Moti at their side. This holds until the next step, or until they ask.</summary>
        public bool Stays { get; private set; }

        public void Stay() => Stays = true;

        /// <summary>The keeper has asked for the way.</summary>
        public void Asked() => Stays = false;

        /// <summary>True at the moment when Moti should set out.</summary>
        /// <param name="step">What comes next.</param>
        /// <param name="isFree">Nothing has to be done now. Then there is time to sit about first.</param>
        /// <param name="away">Metres from the keeper to the place.</param>
        public bool Update(float seconds, string step, bool isFree, float away, bool canLead, bool leads, Vector3 keeper)
        {
            if (step != _step)
            {
                _step = step;
                _pause = isFree ? FreeSeconds : SoonSeconds;
                _stoppedAt = null;
                _led = Stays = false;
            }
            if (leads)
            {
                _led = true;
                return false;
            }
            if (_led)
            {
                _led = false;
                _stoppedAt = keeper;
                _pause = AgainSeconds;
            }
            if (Stays || !canLead || away < AtHand) return false;
            if (_stoppedAt != null && Vector3.Distance(_stoppedAt.Value, keeper) < WalksOn) return false;
            _pause -= seconds;
            if (_pause > 0f) return false;
            // Where no way is found, this is the place to try again from.
            _led = true;
            return true;
        }
    }
}
