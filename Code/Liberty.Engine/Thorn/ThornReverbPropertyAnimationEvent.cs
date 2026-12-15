namespace Liberty.Engine.Thorn;

public sealed class ThornReverbPropertyAnimationEvent : ThornEvent
{
    public PropertySet<ReverbPropertyIndex> AnimatedProperties;

    public ThornReverbProperties TargetProperties;
}
