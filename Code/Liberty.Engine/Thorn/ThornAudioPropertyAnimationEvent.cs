namespace Liberty.Engine.Thorn;

public sealed class ThornAudioPropertyAnimationEvent : ThornEvent
{
    public PropertySet<AudioPropertyIndex> AnimatedProperties;

    public ThornAudioProperties TargetProperties;
}
