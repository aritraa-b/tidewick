using UnityEngine;

namespace Tidewick
{
    /// <summary>Keeps the water plane, and the shaders, at the tide clock's sea height.</summary>
    public class SeaSurface : MonoBehaviour
    {
        static readonly int SeaHeight = Shader.PropertyToID("_SeaHeight");

        /// <summary>The lowest height in the picture of the world's heights, and how far it reaches up.</summary>
        public const float MapFloor = -45f, MapRange = 60f;
        static readonly int WorldHeights = Shader.PropertyToID("_WorldHeights"), WorldPlace = Shader.PropertyToID("_WorldPlace");

        [SerializeField] TideDriver _tide;
        [SerializeField, Tooltip("Where Varuni's own ground ends, the sea takes its depth from this.")] Texture2D _heights;

        void OnEnable()
        {
            if (_heights == null) return;
            Shader.SetGlobalTexture(WorldHeights, _heights);
            Shader.SetGlobalVector(WorldPlace, new Vector4(1f / WorldShape.Size, 0f, MapFloor, MapRange));
        }

        void OnDisable() => Shader.SetGlobalVector(WorldPlace, Vector4.zero);

        void LateUpdate()
        {
            Vector3 position = transform.position;
            position.y = _tide.Clock.SeaHeight;
            transform.position = position;
            Shader.SetGlobalFloat(SeaHeight, position.y);
        }
    }
}
