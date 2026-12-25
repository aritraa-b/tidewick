using System.Linq;
using UnityEngine;

namespace Tidewick
{
    /// <summary>Every item, Exchange rule, fish, letter, lamp repair, islander, boat upgrade and flower in the game.</summary>
    [CreateAssetMenu(menuName = "Tidewick/Catalogue")]
    public class Catalogue : ScriptableObject
    {
        public ItemDefinition[] Items = { };
        public ExchangeRule[] Rules = { };
        public FishDefinition[] Fish = { };
        public LetterDefinition[] Letters = { };
        public LampRepair[] Repairs = { };
        public IslanderDefinition[] Islanders = { };
        public BoatUpgrade[] Upgrades = { };
        public EchoDefinition[] Echoes = { };
        public HomeDefinition[] Homes = { };
        public FlowerDefinition[] Flowers = { };
        public BoatmanDefinition Boatman;
        [Tooltip("Small things that the sea leaves on the beach each night, over and over. The more often one is listed, the more often it comes.")]
        public ItemDefinition[] Drift = { };
        [Tooltip("What the sea gives in return for bread, one at a time.")]
        public ItemDefinition[] Thanks = { };

        public ItemDefinition Item(string id) => Items.FirstOrDefault(item => item.Id == id);

        public FlowerDefinition Flower(string id) => Flowers.FirstOrDefault(flower => flower.Id == id);

        /// <param name="partner">For a rule that joins two items. They may come in either order.</param>
        public ExchangeRule Rule(ItemDefinition item, SeaZone zone, ItemDefinition partner = null) =>
            Rules.FirstOrDefault(rule => rule.Zone == zone
                && (rule.Item == item && rule.Partner == partner || partner != null && rule.Item == partner && rule.Partner == item));

        /// <summary>Something else would join with it there.</summary>
        public bool WantsPartner(ItemDefinition item, SeaZone zone) =>
            Rules.Any(rule => rule.Zone == zone && rule.Partner != null && (rule.Item == item || rule.Partner == item));
    }
}
