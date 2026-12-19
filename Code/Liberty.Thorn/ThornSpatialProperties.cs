using Liberty.Engine.Mathematics;

namespace Liberty.Thorn;

public struct ThornSpatialProperties
{
    public Transform Transform;

    public Quaternion Orientation;

    public ThornSpatialProperties()
    {
        Transform = Transform.Identity;
        Orientation = default;
    }
}
