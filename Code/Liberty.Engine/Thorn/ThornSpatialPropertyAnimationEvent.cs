namespace Liberty.Engine.Thorn;

public sealed class ThornSpatialPropertyAnimationEvent : ThornPropertyAnimationEvent
{
    public ThornSpatialProperties TargetProperties = new();

    public float AxisRotationAngle;

    public Axis AxisRotationAxis;

    public string? TargetPart;

    public uint TargetType;
}
