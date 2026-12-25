using UnityEngine;

namespace Tidewick
{
    /// <summary>
    /// Cuts a long way into parts that are short enough to look for. Between two islands it always goes along the roads
    /// that the tide bares, by way of Varuni.
    /// </summary>
    public static class Roads
    {
        /// <summary>Where the roads leave Varuni.</summary>
        const float Shore = 96f;
        /// <summary>Whoever is further out than this is on a road.</summary>
        const float OnTheRoad = Shore + 14f;
        const float Longest = 75f, Part = 55f, OffTheRoad = 45f;

        /// <summary>Where the next part of the way to a goal ends. The goal itself, once it is near.</summary>
        public static Vector2 NextPart(Vector2 from, Vector2 goal)
        {
            bool isOut = from.magnitude > OnTheRoad, goesOut = goal.magnitude > OnTheRoad;
            if (Vector2.Distance(from, goal) < Longest || !isOut && !goesOut) return goal;
            Isle here = WorldShape.Towards(from.x, from.y), there = WorldShape.Towards(goal.x, goal.y);
            if (isOut && (!goesOut || here != there)) return here.OnPath(Mathf.Max(Shore, Along(here, from) - Part));
            // Only the first part leads to the beginning of the road.
            if (!isOut) return there.OnPath(OnTheRoad + 8f);
            float along = Along(there, from), end = Along(there, goal);
            if (Mathf.Abs(end - along) < Part) return goal;
            bool isBeside = Mathf.Abs(Vector2.Dot(from, there.Side)) > OffTheRoad;
            return there.OnPath(isBeside ? along : along + Part * Mathf.Sign(end - along));
        }

        static float Along(Isle isle, Vector2 at) => Vector2.Dot(at, isle.Way);
    }
}
