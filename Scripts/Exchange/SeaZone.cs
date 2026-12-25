namespace Tidewick
{
    /// <summary>The five rings of seabed, by depth below high water.</summary>
    public enum SeaZone
    {
        Land,
        Churn,
        KelpTerraces,
        DrownedVillage,
        WreckField,
        DeepStair
    }

    /// <summary>What the sea does to things. Each zone does one of them.</summary>
    public enum SeaVerb
    {
        None,
        Polishes,
        Grows,
        Remembers,
        Joins,
        Lights
    }

    public static class SeaZones
    {
        const float ZoneDepth = 8f;

        /// <param name="height">Metres relative to high water, so the seabed is negative.</param>
        public static SeaZone At(float height)
        {
            if (height >= 0f) return SeaZone.Land;
            int ring = (int)(-height / ZoneDepth);
            return ring >= 4 ? SeaZone.DeepStair : SeaZone.Churn + ring;
        }

        /// <summary>
        /// The zone of a place in the world. Depth decides, but never beyond the region on that side of Varuni:
        /// however deep it is, the seabed towards Harita belongs to the Kelp Terraces.
        /// </summary>
        public static SeaZone At(UnityEngine.Vector3 position)
        {
            SeaZone byDepth = At(position.y), region = WorldShape.Towards(position.x, position.z).Region;
            return byDepth < region ? byDepth : region;
        }

        public static SeaVerb Verb(SeaZone zone) => (SeaVerb)zone;     // Both lists run from the shore to the deep.

        public static string Name(SeaZone zone)
        {
            switch (zone)
            {
                case SeaZone.Churn: return "the Churn";
                case SeaZone.KelpTerraces: return "the Kelp Terraces";
                case SeaZone.DrownedVillage: return "the Drowned Village";
                case SeaZone.WreckField: return "the Wreck Field";
                case SeaZone.DeepStair: return "the Deep Stair";
                default: return "dry land";
            }
        }
    }
}
