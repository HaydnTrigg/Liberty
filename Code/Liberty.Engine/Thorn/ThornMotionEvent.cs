namespace Liberty.Engine.Thorn;

public sealed class ThornMotionEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.StartMotion, entity, target)
{
    public float StartTime;

    public float TransitionDuration;

    public float TimeScale = 1.0f;

    public float Weight = 1.0f;

    public string? ScriptName;

    public float Heading = -1.0f;

    public string? LockedBone;

    public float TranslationScale = 1.0f;

    public bool Loop;

    internal override bool Start(uint now)
    {
        SetEndTime();
        ThornCompoundEntity? entity = Entity as ThornCompoundEntity;
        return entity?.Control != null && entity.Control.StartMotion(this);
    }

    internal override bool Update(uint now) => IsRunning(now);

    internal override void Stop()
    {
        (Entity as ThornCompoundEntity)?.Control?.StopMotion(this);
    }
}
