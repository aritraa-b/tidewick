using UnityEngine;

namespace Tidewick
{
    /// <summary>Owns the scene's TideClock and moves it forward each frame.</summary>
    [DefaultExecutionOrder(-100)]
    public class TideDriver : MonoBehaviour
    {
        [SerializeField] TideConfig _config = new TideConfig();
        [SerializeField, Min(0f)] float _startEbbDepth = 8f;

        public TideClock Clock { get; private set; }

        /// <summary>Tide seconds per real second. The rest of the game keeps normal speed.</summary>
        public float Speed { get; set; } = 1f;

        /// <summary>Holds the tide still, for the title screen.</summary>
        public bool Held { get; set; }

        void Awake() => Clock = new TideClock(_config, _startEbbDepth);

        /// <summary>Continues a saved tide. Call before anything listens to the clock.</summary>
        public void Resume(SaveData data) => Clock = data.RestoreClock(_config);

        void Update()
        {
            if (!Held) Clock.Advance(Time.deltaTime * Speed);
        }
    }
}
