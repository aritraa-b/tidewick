namespace Tidewick
{
    /// <summary>Answers where an item could lie.</summary>
    public interface ISeabed
    {
        /// <summary>Finds open ground at a point. False off the map or inside an obstacle.</summary>
        bool TryGetOpenGround(float x, float z, out float height);
    }
}
