namespace Liberty.Engine.Thorn;

public sealed class ThornLightPropertyAnimationEvent : ThornEvent
{
    public PropertySet<LightPropertyIndex> AnimatedProperties;

    public ThornLightProperties TargetProperties;
}
