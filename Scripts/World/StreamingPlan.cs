using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tidewick
{
    /// <summary>A part of the world that is loaded only while the keeper is near it.</summary>
    [Serializable]
    public class WorldRegion
    {
        public string Scene;

        /// <summary>The region lies within Reach of the line between these, or in the square round From when it is an island.</summary>
        public Vector2 From, To;
        public float Reach;
        public bool Square;

        public float DistanceTo(Vector2 at)
        {
            if (Square)
            {
                Vector2 away = at - From;
                var outside = new Vector2(Mathf.Max(0f, Mathf.Abs(away.x) - Reach), Mathf.Max(0f, Mathf.Abs(away.y) - Reach));
                return outside.magnitude;
            }
            Vector2 along = To - From;
            float t = Mathf.Clamp01(Vector2.Dot(at - From, along) / along.sqrMagnitude);
            return Mathf.Max(0f, Vector2.Distance(at, From + along * t) - Reach);
        }
    }

    /// <summary>
    /// Decides which regions should be loaded. A region is let go further away than it was fetched,
    /// so that walking to and fro across a line does not load it again and again.
    /// </summary>
    public class StreamingPlan
    {
        public const float LoadWithin = 150f, KeepWithin = 300f;

        readonly IReadOnlyList<WorldRegion> _regions;
        readonly bool[] _wanted;

        public StreamingPlan(IReadOnlyList<WorldRegion> regions)
        {
            _regions = regions;
            _wanted = new bool[regions.Count];
        }

        public bool Wants(int region) => _wanted[region];

        public void Update(Vector2 at)
        {
            for (int i = 0; i < _wanted.Length; i++)
                _wanted[i] = _regions[i].DistanceTo(at) < (_wanted[i] ? KeepWithin : LoadWithin);
        }

        /// <summary>The whole world's regions: a square of ground for each outer island, and the things along each path.</summary>
        public static List<WorldRegion> Regions()
        {
            var regions = new List<WorldRegion>();
            foreach (Isle isle in WorldShape.Isles)
            {
                var square = new Vector2(Mathf.Round(isle.Centre.x / WorldShape.Tile), Mathf.Round(isle.Centre.y / WorldShape.Tile)) * WorldShape.Tile;
                regions.Add(new WorldRegion { Scene = isle.Name, Square = true, From = square, To = square, Reach = WorldShape.Tile / 2f });
                regions.Add(new WorldRegion
                {
                    Scene = isle.Region.ToString(), From = isle.OnPath(270f), To = isle.OnPath(isle.Distance - WorldShape.IsleRadius), Reach = 30f
                });
            }
            return regions;
        }
    }
}
