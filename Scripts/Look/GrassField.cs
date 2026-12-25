using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tidewick
{
    /// <summary>
    /// Draws the meadow round whichever camera is looking. The terrain is divided into squares, and each square near
    /// enough is drawn as batches of blades. The shader finds each blade's place, so nothing is stored for them.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Terrain))]
    public class GrassField : MonoBehaviour
    {
        const float Square = 10f;
        const int BladesInBatch = 64, PointsInBlade = 7;
        const float LeastGrass = 0.45f;         // As in the shader.

        static readonly int PatchId = Shader.PropertyToID("_Patch"), Keeper = Shader.PropertyToID("_GrassKeeper"),
            Heights = Shader.PropertyToID("_GroundHeights"), GroundPlace = Shader.PropertyToID("_GroundPlace"), GroundHeight = Shader.PropertyToID("_GroundHeight");
        /// <summary>The same blade with five, three and one triangle, and how far away each of the first two is still drawn.</summary>
        static readonly int[][] Shapes = { new[] { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5, 4, 6, 5 }, new[] { 0, 2, 1, 1, 2, 3, 2, 6, 3 }, new[] { 0, 6, 1 } };
        static readonly float[] ShapeReach = { 9f, 24f };
        static readonly string[] SharedColours = { "_Grass", "_GrassShade", "_Straw", "_GrassLush" };

        [SerializeField] Material _material;
        [SerializeField, Tooltip("Blades make way for this.")] Transform _keeper;
        [SerializeField, Tooltip("Blades for each square metre, close to the camera.")] float _density = 170f;
        [SerializeField, Tooltip("Metres with every blade.")] float _full = 11f;
        [SerializeField, Tooltip("Metres to the last blade.")] float _reach = 95f;
        [SerializeField] float _makeWay = 0.75f;

        static readonly List<GrassField> Fields = new List<GrassField>();

        readonly List<Bounds> _squares = new List<Bounds>();
        readonly int[] _starts = new int[Shapes.Length];
        readonly Plane[] _view = new Plane[6];
        MaterialPropertyBlock _values;
        GraphicsBuffer _indices;
        Terrain _terrain;

        void OnEnable()
        {
            _terrain = GetComponent<Terrain>();
            _values = new MaterialPropertyBlock();
            var indices = new List<ushort>();
            for (int s = 0; s < Shapes.Length; s++)
            {
                _starts[s] = indices.Count;
                for (int blade = 0; blade < BladesInBatch; blade++)
                    foreach (int point in Shapes[s]) indices.Add((ushort)(point + blade * PointsInBlade));
            }
            _indices = new GraphicsBuffer(GraphicsBuffer.Target.Index, indices.Count, sizeof(ushort));
            _indices.SetData(indices);
            FindSquares();
            Fields.Add(this);
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            Fields.Remove(this);
            if (Fields.Count == 0) Shader.SetGlobalVector(GroundPlace, Vector4.zero);
            _indices?.Release();
            _indices = null;
        }

        /// <summary>Remembers the squares of the terrain that hold any grass, so that the sea costs nothing.</summary>
        void FindSquares()
        {
            _squares.Clear();
            TerrainData data = _terrain.terrainData;
            Vector3 corner = _terrain.transform.position;
            int count = Mathf.CeilToInt(data.size.x / Square), paint = data.alphamapResolution;
            for (int z = 0; z < count; z++)
            for (int x = 0; x < count; x++)
            {
                float u = x * Square / data.size.x, v = z * Square / data.size.z, share = Square / data.size.x;
                float low = float.MaxValue, high = float.MinValue;
                for (int i = 0; i <= 16; i++)
                {
                    float height = data.GetInterpolatedHeight(u + i % 4 / 3f * share, v + i / 4 / 4f * share);
                    low = Mathf.Min(low, height);
                    high = Mathf.Max(high, height);
                }
                if (high + corner.y < 0f) continue;     // Grass never grows below high water.

                int fromX = Mathf.FloorToInt(u * paint), fromZ = Mathf.FloorToInt(v * paint), wide = Mathf.CeilToInt(share * paint) + 1;
                float[,,] layers = data.GetAlphamaps(fromX, fromZ, Mathf.Min(wide, paint - fromX), Mathf.Min(wide, paint - fromZ));
                float most = 0f;
                for (int b = 0; b < layers.GetLength(0); b++)
                for (int a = 0; a < layers.GetLength(1); a++) most = Mathf.Max(most, layers[b, a, 0]);
                if (most < LeastGrass) continue;

                var square = new Bounds();
                square.SetMinMax(corner + new Vector3(x * Square, low - 0.5f, z * Square), corner + new Vector3((x + 1) * Square, high + 1.5f, (z + 1) * Square));
                _squares.Add(square);
            }
        }

        float DistanceTo(Vector3 eye)
        {
            Vector3 middle = _terrain.transform.position + _terrain.terrainData.size / 2f;
            return Mathf.Max(Mathf.Abs(eye.x - middle.x), Mathf.Abs(eye.z - middle.z));
        }

        bool IsNearest(Vector3 eye)
        {
            foreach (GrassField field in Fields)
                if (field != this && field.DistanceTo(eye) < DistanceTo(eye)) return false;
            return true;
        }

        void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (_material == null || camera.cameraType == CameraType.Preview || camera.cameraType == CameraType.Reflection) return;
            TerrainData data = _terrain.terrainData;
            if (_terrain.normalmapTexture == null) return;      // Only while the terrain is still loading.

            _values.SetTexture("_GroundNormals", _terrain.normalmapTexture);
            _values.SetTexture("_GroundLayers", data.alphamapTextures[0]);
            Vector3 corner = _terrain.transform.position;
            float points = data.heightmapResolution;
            var place = new Vector4(corner.x, corner.z, 1f / data.size.x, 1f / data.size.z);
            // The first and last heights lie in the middle of the outermost pixels.
            var height = new Vector4(corner.y, data.heightmapScale.y * 65535f / 32766f, (points - 1f) / points, 0.5f / points);
            _values.SetTexture(Heights, data.heightmapTexture);
            _values.SetVector(GroundPlace, place);
            _values.SetVector(GroundHeight, height);
            // The sea reads these too, for how deep it is, and takes them from the ground that the camera is over.
            if (IsNearest(camera.transform.position))
            {
                Shader.SetGlobalTexture(Heights, data.heightmapTexture);
                Shader.SetGlobalVector(GroundPlace, place);
                Shader.SetGlobalVector(GroundHeight, height);
            }
            _values.SetVector("_GrassReach", new Vector4(_full, _reach));
            foreach (string colour in SharedColours) _values.SetColor(colour, _terrain.materialTemplate.GetColor(colour));
            // A field in a scene of its own borrows the keeper from Varuni's.
            if (_keeper == null)
                foreach (GrassField field in Fields)
                    if (field._keeper != null) _keeper = field._keeper;
            Vector3 keeper = _keeper != null ? _keeper.position : Vector3.down * 1000f;
            _values.SetVector(Keeper, new Vector4(keeper.x, keeper.y, keeper.z, _makeWay));

            Vector3 eye = camera.transform.position;
            GeometryUtility.CalculateFrustumPlanes(camera, _view);
            float most = _density * Square * Square;
            foreach (Bounds square in _squares)
            {
                Vector3 nearest = square.ClosestPoint(eye);
                float away = new Vector2(nearest.x - eye.x, nearest.z - eye.z).magnitude;
                if (away > _reach || !GeometryUtility.TestPlanesAABB(_view, square)) continue;
                float share = Mathf.Pow(Mathf.Clamp01(_full / Mathf.Max(away, 0.1f)), 1.5f);
                int batches = Mathf.CeilToInt(most * share / BladesInBatch);
                _values.SetVector(PatchId, new Vector4(square.min.x, square.min.z, Square, most));
                int shape = away < ShapeReach[0] ? 0 : away < ShapeReach[1] ? 1 : 2;
                var settings = new RenderParams(_material)
                {
                    camera = camera,
                    worldBounds = square,
                    matProps = _values,
                    receiveShadows = true,
                    shadowCastingMode = ShadowCastingMode.Off,
                    layer = gameObject.layer
                };
                Graphics.RenderPrimitivesIndexed(settings, MeshTopology.Triangles, _indices, BladesInBatch * Shapes[shape].Length, _starts[shape], batches);
            }
        }
    }
}
