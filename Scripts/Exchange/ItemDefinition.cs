using UnityEngine;

namespace Tidewick
{
    /// <summary>One kind of thing the keeper can carry and leave for the sea.</summary>
    [CreateAssetMenu(menuName = "Tidewick/Item")]
    public class ItemDefinition : ScriptableObject
    {
        [Tooltip("Written into save files. Never change it once players have saves.")]
        public string Id;
        public string DisplayName;
        public GameObject Model;
        [Tooltip("Shown in the satchel.")] public Sprite Picture;

        [Tooltip("The story needs it, so a caught keeper finds it at the lighthouse instead of losing it to the sea.")]
        public bool IsStory;

        [Tooltip("Too heavy to carry. The keeper ties a float to it, and winches it up from the boat.")]
        public bool IsHeavy;

        [Min(0f), Tooltip("Food for the sea. Given at low water, it keeps the sea away for this many seconds more.")]
        public float LongerLowWater;

        [Tooltip("Glass that can hang in the old banyan as a light.")]
        public bool HangsInTree;

        [Tooltip("How it hangs there, in its own colour. Only for the rare ones, which the sea gives as thanks. Empty for the usual green.")]
        public GameObject InTree;

        public bool IsRare => InTree != null;

        [TextArea, Tooltip("Journal note for when the sea has no use for this item.")]
        public string BarnacleNote;
    }
}
