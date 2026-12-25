using UnityEngine;

namespace Tidewick
{
    /// <summary>One actual item in the world or in the satchel.</summary>
    public class ItemInstance
    {
        public ItemInstance(int id, ItemDefinition item, Vector3 position)
        {
            Id = id;
            Item = item;
            Position = position;
        }

        public int Id { get; }
        public ItemDefinition Item { get; set; }
        public Vector3 Position { get; set; }

        /// <summary>The keeper left it on the seabed and has not picked it up again.</summary>
        public bool LeftOut { get; set; }

        /// <summary>The next high water will change it.</summary>
        public bool AwaitingSea { get; set; }

        /// <summary>The sea has changed it at least once.</summary>
        public bool Changed { get; set; }

        public bool Barnacled { get; set; }

        /// <summary>The sea has left it as thanks for bread, and the keeper has not picked it up yet.</summary>
        public bool IsThanks { get; set; }

        /// <summary>What it was before the last change. Null once the keeper has seen the result.</summary>
        public ItemDefinition UnseenOrigin { get; set; }

        /// <summary>What the sea joined to it in that change, or null.</summary>
        public ItemDefinition UnseenPartner { get; set; }

        public SeaZone UnseenZone { get; set; }

        /// <summary>A float is tied to it, so it can be found from the boat.</summary>
        public bool HasFloat { get; set; }
    }
}
