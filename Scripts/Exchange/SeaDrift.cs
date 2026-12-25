using UnityEngine;

namespace Tidewick
{
    /// <summary>Picks where the sea sets an item down: nearby, open, and dry at the next low water.</summary>
    public static class SeaDrift
    {
        public const float MaxDistance = 15f;

        const float Margin = 0.3f;
        const int Tries = 32;
        const float WiderStep = 5f;
        const float WidestSearch = 200f;

        public static Vector3 Pick(Vector3 from, float ebbDepth, ISeabed seabed, SeededRandom random)
        {
            for (int i = 0; i < Tries; i++)
            {
                float distance = MaxDistance * Mathf.Sqrt(random.Value());
                if (TrySpot(from, distance, random, ebbDepth, seabed, out Vector3 spot)) return spot;
            }

            // The ground may not be loaded, because the keeper has gone home. Where they stood to leave it is good enough.
            if (from.y > -ebbDepth + Margin) return from;

            // Lost beyond the low waterline: the sea carries it further, until it can be reached.
            for (float distance = MaxDistance; distance < WidestSearch; distance += WiderStep)
                for (int i = 0; i < Tries; i++)
                    if (TrySpot(from, distance, random, ebbDepth, seabed, out Vector3 spot)) return spot;

            return from;
        }

        static bool TrySpot(Vector3 from, float distance, SeededRandom random, float ebbDepth, ISeabed seabed,
            out Vector3 spot)
        {
            float angle = random.Range(0f, 2f * Mathf.PI);
            float x = from.x + Mathf.Sin(angle) * distance;
            float z = from.z + Mathf.Cos(angle) * distance;
            bool open = seabed.TryGetOpenGround(x, z, out float height);
            spot = new Vector3(x, height, z);
            return open && height < -Margin && height > -ebbDepth + Margin;
        }
    }
}
