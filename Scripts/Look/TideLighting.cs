using UnityEngine;
using UnityEngine.Rendering;

namespace Tidewick
{
    /// <summary>Lights the scene for the current moment of the tide.</summary>
    [ExecuteAlways]
    public class TideLighting : MonoBehaviour
    {
        static readonly int SkyTop = Shader.PropertyToID("_TideSkyTop");
        static readonly int SkyHorizon = Shader.PropertyToID("_TideSkyHorizon");
        static readonly int NightId = Shader.PropertyToID("_TideNight");

        [SerializeField] TideDriver _tide;
        [SerializeField] TideLooks _looks;
        [SerializeField] Light _light;
        [SerializeField, Tooltip("Lit at night, at the strength set here.")] Light[] _lanterns = { };
        [SerializeField] float _lanternStrength = 12f;
        [SerializeField, Tooltip("Shown while the game is not playing, in seconds from the start of a tide.")]
        float _previewSeconds = 300f;

        const float CatchUpPerSecond = 1.5f;

        double _behind;             // Tide seconds. Light eases after a jump, such as when the keeper rings the bell.
        double _lastTime = -1;
        double? _pinned;            // Tide seconds.

        /// <summary>0 by day, 1 at night.</summary>
        public float Night { get; private set; }

        /// <summary>Shows the light of this moment at once.</summary>
        public void Snap() => _lastTime = -1;

        /// <summary>Keeps the light of one hour, whatever the sea does. For the title and the opening.</summary>
        public void Pin(TidePhase phase, float progress)
        {
            TideConfig day = _tide.Clock.Config;
            _pinned = day.StartOf(phase) + progress * day.SecondsOf(phase);
        }

        public void Unpin()
        {
            if (_pinned == null) return;
            _pinned = null;
            Snap();
        }

        void LateUpdate()
        {
            if (_looks == null || _looks.Moments.Length == 0) return;
            TideClock clock = Application.isPlaying ? _tide.Clock : null;
            Apply(clock != null
                ? _looks.At(_pinned ?? ShownSeconds(clock), clock.Config)
                : _looks.At(_previewSeconds, new TideConfig()));
        }

        double ShownSeconds(TideClock clock)
        {
            double step = clock.Time - _lastTime;
            bool jumped = _lastTime >= 0 && step > 10;
            _behind = _lastTime < 0 ? 0 : (_behind + (jumped ? step : 0)) * System.Math.Exp(-CatchUpPerSecond * Time.deltaTime);
            _lastTime = clock.Time;
            double cycle = clock.Config.CycleSeconds;
            return ((clock.SecondsInCycle - _behind) % cycle + cycle) % cycle;
        }

        void Apply(TideLook look)
        {
            if (CottageRoom.KeeperIsIn) CottageRoom.Only.Light.Adapt(ref look);
            _light.transform.rotation = Quaternion.Euler(look.LightHeight, look.LightDirection + 180f, 0f);
            _light.color = look.Light;
            _light.intensity = look.LightStrength;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.Ambient;
            RenderSettings.ambientEquatorColor = Color.Lerp(look.Ambient, look.Bounce, 0.5f);
            RenderSettings.ambientGroundColor = look.Bounce;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = look.SkyHorizon;
            RenderSettings.fogStartDistance = look.FogStart;
            RenderSettings.fogEndDistance = look.FogEnd;

            // Unlike material colours, global ones are not converted for us.
            Shader.SetGlobalColor(SkyTop, look.SkyTop.linear);
            Shader.SetGlobalColor(SkyHorizon, look.SkyHorizon.linear);
            Shader.SetGlobalFloat(NightId, look.Night);
            Night = look.Night;
            foreach (Light lantern in _lanterns) lantern.intensity = _lanternStrength * look.Night;
        }
    }
}
