namespace Liberty.Engine.Thorn;

public sealed class ThornCameraPropertyAnimationEvent : ThornEvent
{
    public PropertySet<CameraPropertyIndex> AnimatedProperties;

    public ThornCameraProperties TargetProperties;
}
