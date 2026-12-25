using UnityEngine;

namespace Tidewick
{
    /// <summary>
    /// The sea all around. Soft noise comes from six fixed sides of the world, each as loud as the water there is near, so
    /// that it turns when the player looks round. Where the waterline is close, single waves break along it.
    /// </summary>
    public class SeaSound : MonoBehaviour
    {
        const float Ring = 10f, FadePerSecond = 0.25f;
        const float FirstStep = 5f, Widens = 1.22f, Furthest = 260f, AtTheFeet = 9f;

        [SerializeField] TideDriver _tide;
        [SerializeField, Tooltip("One for each side, all the way round, beginning in the north.")] AudioSource[] _sides = { };
        [SerializeField, Tooltip("They take turns.")] AudioSource[] _waves = { };
        [SerializeField] AudioClip[] _breaks = { };
        [SerializeField, Range(0f, 1f)] float _loudest = 0.1f;
        [SerializeField, Range(0f, 1f)] float _waveLoudest = 0.13f;

        readonly WorldShape _world = new WorldShape();
        AudioLowPassFilter[] _ears;
        float[] _away;
        Transform _listener;
        float _untilWave = 2f;
        int _asked, _turn;

        void Start()
        {
            _listener = FindAnyObjectByType<AudioListener>().transform;
            _away = new float[_sides.Length];
            _ears = new AudioLowPassFilter[_sides.Length];
            for (int i = 0; i < _sides.Length; i++)
            {
                _ears[i] = _sides[i].GetComponent<AudioLowPassFilter>();
                _away[i] = ToWater(Way(i));
                _sides[i].volume = 0f;
                // Two sides may share a loop, but never a moment of it.
                _sides[i].time = _sides[i].clip.length * i / _sides.Length;
                _sides[i].Play();
            }
        }

        void Update()
        {
            // One side after another. Nobody walks so fast that this is late.
            _asked = (_asked + 1) % _sides.Length;
            _away[_asked] = ToWater(Way(_asked));
            for (int i = 0; i < _sides.Length; i++)
            {
                Vector3 way = Way(i);
                _sides[i].transform.position = _listener.position + way * Ring;
                float loud = _loudest * SeaMix.Side(_away[i], _tide.Clock.Phase, CottageRoom.KeeperIsIn) * Options.Sounds;
                _sides[i].volume = Mathf.MoveTowards(_sides[i].volume, loud, FadePerSecond * Time.unscaledDeltaTime);
                _ears[i].cutoffFrequency = SeaMix.Highest(Vector3.Dot(way, _listener.forward));
            }
            _untilWave -= Time.deltaTime;
            if (_untilWave <= 0f) Break();
        }

        /// <summary>A wave turns over at the waterline, on one of the sides where the sea is near.</summary>
        void Break()
        {
            _untilWave = SeaMix.NextWave(Random.value);
            int near = 0;
            for (int i = 1; i < _away.Length; i++)
                if (_away[i] < _away[near]) near = i;
            int side = (near + Random.Range(-1, 2) + _away.Length) % _away.Length;
            if (_away[side] > SeaMix.WavesReach) side = near;
            if (_away[side] > SeaMix.WavesReach || CottageRoom.KeeperIsIn) return;
            _turn = (_turn + 1) % _waves.Length;
            AudioSource wave = _waves[_turn];
            Vector3 way = Quaternion.Euler(0f, Random.Range(-24f, 24f), 0f) * Way(side);
            // Somebody in a boat has water at their feet. The waves are never quite that near.
            Vector3 at = _listener.position + way * Mathf.Max(AtTheFeet, _away[side]);
            wave.transform.position = new Vector3(at.x, _tide.Clock.SeaHeight, at.z);
            wave.pitch = Random.Range(0.86f, 1.02f);
            wave.volume = _waveLoudest * Random.Range(0.6f, 1f) * Options.Sounds;
            wave.clip = _breaks[Random.Range(0, _breaks.Length)];
            wave.Play();
        }

        Vector3 Way(int side) => Quaternion.Euler(0f, 360f * side / _sides.Length, 0f) * Vector3.forward;

        float ToWater(Vector3 way)
        {
            float sea = _tide.Clock.SeaHeight, step = FirstStep;
            Vector3 from = _listener.position;
            for (float far = 0f; far < Furthest; far += step, step *= Widens)
                if (_world.HeightAt(new Vector2(from.x + way.x * far, from.z + way.z * far)) < sea) return far;
            return Furthest;
        }
    }
}
