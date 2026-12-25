using UnityEngine;

namespace Tidewick
{
    /// <summary>The layers of the one piece of music, in the order that MusicPlayer holds them.</summary>
    public enum MusicLayer
    {
        Piano,
        Strings,
        Full,
        Churn,
        Kelp,
        Village,
        Wreck,
        Deep,
        Ragini,
        Echo,
        Home
    }

    /// <summary>How loud each layer is for the height of the sea and the place where the keeper stands.</summary>
    public static class MusicMix
    {
        /// <summary>
        /// The music plays once through, and then leaves the shore to the sea for half as long. So it comes back in the
        /// middle of the tune one time, and at its beginning the next.
        /// </summary>
        const double Plays = 1, PlaysAndRests = 1.5;

        /// <summary>The music is what one hears first, and still quiet.</summary>
        const float Beneath = 0.55f;

        /// <param name="level">Height of the sea: 0 at its lowest, 1 at high water.</param>
        /// <param name="turns">How many times the music has gone round since it began, with the fraction.</param>
        /// <param name="raginiIsHome">Then she plays along whenever everyone does.</param>
        /// <param name="echo">From 0 to 1: how near an echo is that waits to be heard.</param>
        /// <param name="home">From 0 to 1: how much the cottage's evening tune takes over. It is the same tune an octave lower, so they blend.</param>
        public static float Volume(MusicLayer layer, TidePhase phase, float level, double turns, SeaZone zone, bool raginiIsHome = false, float echo = 0f, float home = 0f)
        {
            // An echo is there to be found, so it never rests.
            if (layer == MusicLayer.Echo) return (1f - home) * 0.4f * Rise(0f, 1f, echo);
            if (turns % PlaysAndRests >= Plays) return 0f;
            return Beneath * (layer == MusicLayer.Home ? 0.5f * home : (1f - home) * Outside(layer, phase, level, zone, raginiIsHome));
        }

        /// <summary>How much of the cottage's evening is round somebody: all of it in the house, and in the yard more and more as it grows dark.</summary>
        /// <param name="away">Metres from the middle of the yard.</param>
        /// <param name="night">0 by day, 1 at night.</param>
        public static float Home(bool isIn, float away, float night) => isIn ? 1f : 0.8f * night * Rise(YardEnds, YardStarts, away);

        const float YardStarts = 10f, YardEnds = 26f;

        static float Outside(MusicLayer layer, TidePhase phase, float level, SeaZone zone, bool raginiIsHome)
        {
            float Voice(SeaZone where) => zone == where && phase != TidePhase.HighWater ? 0.3f : 0f;
            switch (layer)
            {
                case MusicLayer.Piano: return 0.5f;
                case MusicLayer.Strings: return 0.3f + 0.1f * Rise(0f, 0.5f, level);
                case MusicLayer.Full: return 0.32f * Rise(0.6f, 1f, level);
                case MusicLayer.Churn: return Voice(SeaZone.Churn);
                case MusicLayer.Kelp: return Voice(SeaZone.KelpTerraces);
                case MusicLayer.Village: return Voice(SeaZone.DrownedVillage);
                case MusicLayer.Wreck: return Voice(SeaZone.WreckField);
                case MusicLayer.Deep: return Voice(SeaZone.DeepStair);
                case MusicLayer.Ragini: return raginiIsHome ? 0.3f * Rise(0.6f, 1f, level) : 0f;
                default: return 0f;
            }
        }

        static float Rise(float from, float to, float value) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));
    }
}
