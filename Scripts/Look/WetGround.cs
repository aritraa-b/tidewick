using Unity.Collections;
using UnityEngine;

namespace Tidewick
{
    /// <summary>Gives the shaders one row of wetness, by world height, for the whole seabed.</summary>
    [DefaultExecutionOrder(50)]
    public class WetGround : MonoBehaviour
    {
        const int Heights = 512;
        const float Lowest = -40f;
        const float Highest = 1f;

        static readonly int Row = Shader.PropertyToID("_WetGround");
        static readonly int Range = Shader.PropertyToID("_WetGroundRange");

        [SerializeField] TideDriver _tide;

        Texture2D _row;
        double _shownTime = -1;

        void OnEnable()
        {
            _row = new Texture2D(Heights, 1, TextureFormat.R8, false, true)
            {
                name = "Wet Ground",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            Shader.SetGlobalTexture(Row, _row);
            // Lowest height, 1 / span, and 1 to say that the row exists.
            Shader.SetGlobalVector(Range, new Vector4(Lowest, 1f / (Highest - Lowest), 1f));
            _shownTime = -1;
        }

        void OnDisable()
        {
            Shader.SetGlobalVector(Range, Vector4.zero);
            Destroy(_row);
        }

        void LateUpdate()
        {
            TideClock clock = _tide.Clock;
            if (clock.Time == _shownTime) return;
            _shownTime = clock.Time;

            NativeArray<byte> row = _row.GetPixelData<byte>(0);
            for (int i = 0; i < Heights; i++)
            {
                float height = Mathf.Lerp(Lowest, Highest, (i + 0.5f) / Heights);
                row[i] = (byte)(255f * Drying.Wetness(height, clock.SecondsInCycle, clock.Config, clock.EbbDepth));
            }
            _row.Apply(false);
        }
    }
}
