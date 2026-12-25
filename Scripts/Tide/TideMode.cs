namespace Tidewick
{
    /// <summary>The usual, unhurried tide, a quicker one, and one that waits for the player.</summary>
    public enum TideMode
    {
        Gentle,

        /// <summary>Low water lasts half as long.</summary>
        Brisk,

        /// <summary>The sea stays low until the keeper rings the bell.</summary>
        Bell
    }
}
