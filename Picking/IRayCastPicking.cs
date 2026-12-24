
namespace GLFrameworkEngine
{
    public interface IRayCastPicking
    {
        BoundingNode GetRayBounding();
    }

    public interface IRayCastPickingMinSize : IRayCastPicking
    {
        /// <summary>
        /// The smallest clickable radius in screen pixels.
        /// </summary>
        float MinPickingRadius { get; }
    }
}
