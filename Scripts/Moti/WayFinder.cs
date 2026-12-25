using System.Collections.Generic;
using UnityEngine;

namespace Tidewick
{
    /// <summary>What the way finder has to know about the ground.</summary>
    public interface IWayGround
    {
        /// <summary>The ground at a spot, for somebody who comes from a height near it. False in deep water, in a wall or over nothing.</summary>
        bool TryStand(Vector2 at, float from, out float height);

        /// <summary>Nothing solid stands between two neighbouring spots.</summary>
        bool IsOpen(Vector3 from, Vector3 to);
    }

    /// <summary>
    /// Finds a way over the ground from one place to another: up a stair, round a wall, along the edge of the water. It
    /// searches a grid a little at a time, so that no single frame has to wait for it. When there is no way, it leads to
    /// the nearest spot that can be reached.
    /// </summary>
    public class WayFinder
    {
        public const float Step = 1f;

        const float SteepestUp = 0.95f, SteepestDown = 1.3f, SlopeCosts = 1.5f;
        /// <summary>Somebody follows, and not always in the same steps. A gentle way is worth a detour of many metres.</summary>
        const float Steep = 0.55f, SteepCosts = 22f, EdgeCosts = 5f;
        const float Eagerness = 1.25f, Arrived = 1.3f, ArrivedHeight = 2.5f;
        const int MostSpots = 14000;

        static readonly Vector2Int[] Ways =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1)
        };

        struct Spot
        {
            public Vector3 At;
            public Vector3Int From;
            public float Cost;
            public bool IsDone;
        }

        readonly IWayGround _ground;
        readonly Dictionary<Vector3Int, Spot> _spots = new Dictionary<Vector3Int, Spot>();
        readonly SortedSet<(float cost, int order, Vector3Int spot)> _open = new SortedSet<(float, int, Vector3Int)>(Comparer<(float cost, int order, Vector3Int spot)>.Create(
            (a, b) => a.cost != b.cost ? a.cost.CompareTo(b.cost) : a.order.CompareTo(b.order)));
        readonly Vector3 _from, _to;
        Vector3Int _start, _best;
        float _bestLeft = float.PositiveInfinity;
        int _order;
        readonly bool[] _stands = new bool[Ways.Length];
        readonly float[] _heights = new float[Ways.Length];

        public WayFinder(Vector3 from, Vector3 to, IWayGround ground)
        {
            _ground = ground;
            _from = from;
            _to = to;
            _start = _best = Cell(from);
            _spots[_start] = new Spot { At = from, From = _start };
            _bestLeft = Left(from);
            _open.Add((0f, _order++, _start));
        }

        public bool IsOver { get; private set; }

        /// <summary>The way goes all the way there.</summary>
        public bool Arrives { get; private set; }

        /// <summary>The way that was found, from the first step to the last.</summary>
        public List<Vector3> Way { get; private set; }

        /// <summary>Looks at some more spots. Returns true once the search is over.</summary>
        public bool Search(int spots)
        {
            while (!IsOver && spots-- > 0)
            {
                if (_open.Count == 0 || _spots.Count > MostSpots)
                {
                    Finish(_best);
                    break;
                }
                (float cost, int order, Vector3Int spot) first = _open.Min;
                _open.Remove(first);
                Vector3Int cell = first.spot;
                Spot spot = _spots[cell];
                if (spot.IsDone) continue;
                spot.IsDone = true;
                _spots[cell] = spot;
                float left = Left(spot.At);
                if (left < _bestLeft)
                {
                    _bestLeft = left;
                    _best = cell;
                }
                if (Flat(spot.At - _to).magnitude < Arrived && Mathf.Abs(spot.At.y - _to.y) < ArrivedHeight)
                {
                    Arrives = true;
                    Finish(cell);
                    break;
                }
                LookRound(cell, spot);
            }
            return IsOver;
        }

        void LookRound(Vector3Int cell, Spot spot)
        {
            // Whoever walks along an edge or across a steep slope soon slides off it.
            bool isEdge = false;
            for (int i = 0; i < Ways.Length; i++)
            {
                Vector2Int way = Ways[i];
                _stands[i] = _ground.TryStand(new Vector2((cell.x + way.x) * Step, (cell.z + way.y) * Step), spot.At.y, out _heights[i]);
                isEdge |= _stands[i] && Mathf.Abs(_heights[i] - spot.At.y) > Steep * Step * way.magnitude;
            }
            for (int i = 0; i < Ways.Length; i++)
            {
                if (!_stands[i]) continue;
                Vector2Int way = Ways[i];
                float far = Step * way.magnitude, rise = _heights[i] - spot.At.y;
                if (rise > SteepestUp * far || -rise > SteepestDown * far) continue;
                var there = new Vector3((cell.x + way.x) * Step, _heights[i], (cell.z + way.y) * Step);
                Vector3Int next = Cell(there);
                float cost = spot.Cost + far * (isEdge ? EdgeCosts : 1f) + (rise > Steep * far ? SteepCosts : SlopeCosts) * Mathf.Abs(rise);
                if (_spots.TryGetValue(next, out Spot known) && (known.IsDone || known.Cost <= cost)) continue;
                if (!_ground.IsOpen(spot.At, there)) continue;
                _spots[next] = new Spot { At = there, From = cell, Cost = cost };
                _open.Add((cost + Eagerness * Left(there), _order++, next));
            }
        }

        void Finish(Vector3Int last)
        {
            IsOver = true;
            Way = new List<Vector3>();
            for (Vector3Int cell = last; cell != _start; cell = _spots[cell].From) Way.Add(_spots[cell].At);
            Way.Reverse();
            Straighten();
        }

        /// <summary>Takes out spots that lie on a straight line between their neighbours, so that a run looks like one.</summary>
        void Straighten()
        {
            for (int i = Way.Count - 2; i > 0; i--)
                if (Vector3.Angle(Way[i] - Way[i - 1], Way[i + 1] - Way[i]) < 4f && Vector3.Distance(Way[i - 1], Way[i + 1]) < 5f) Way.RemoveAt(i);
        }

        float Left(Vector3 at) => Vector3.Distance(at, _to);

        /// <summary>Two floors, one above the other, are different spots.</summary>
        static Vector3Int Cell(Vector3 at) => new Vector3Int(Mathf.RoundToInt(at.x / Step), Mathf.RoundToInt(at.y / 2f), Mathf.RoundToInt(at.z / Step));

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
