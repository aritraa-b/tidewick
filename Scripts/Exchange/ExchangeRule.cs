using UnityEngine;

namespace Tidewick
{
    /// <summary>What one zone of the sea turns one item into, or two items that were left close together.</summary>
    [CreateAssetMenu(menuName = "Tidewick/Exchange Rule")]
    public class ExchangeRule : ScriptableObject
    {
        public ItemDefinition Item;
        [Tooltip("Only for joining: this must lie close to the item, and becomes part of the result.")] public ItemDefinition Partner;
        public SeaZone Zone;
        public ItemDefinition Result;
        [TextArea] public string JournalNote;
    }
}
