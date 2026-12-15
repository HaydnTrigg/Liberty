namespace Liberty.Engine.Thorn;

public sealed class ThornSpatialPropertyAnimationEvent : ThornEvent
{
    public PropertySet<SpatialPropertyIndex> AnimatedProperties;

    public ThornSpatialProperties TargetProperties = new();

    public bool QuaternionOrientation;

    public float AxisRotationAngle;

    public Axis AxisRotationAxis;

    public string? TargetPart;

    public ThornTargetType TargetType;
}
