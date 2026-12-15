namespace Liberty.Engine.Thorn;

public sealed class ThornMotionEvent : ThornEvent
{
    public float StartTime;

    public float TransitionDuration;

    public float TimeScale;

    public float Weight;

    public string? ScriptName;

    public float Heading;

    public string? LockedBone;

    public float TranslationScale;

    public bool Loop;
}
