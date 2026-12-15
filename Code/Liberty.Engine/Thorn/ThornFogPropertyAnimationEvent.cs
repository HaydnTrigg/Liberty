namespace Liberty.Engine.Thorn;

public sealed class ThornFogPropertyAnimationEvent : ThornEvent
{
    public PropertySet<FogPropertyIndex> AnimatedProperties;

    public ThornFogProperties TargetProperties;
}
