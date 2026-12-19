namespace Liberty.Engine.Thorn;

public sealed class ThornSoundEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.StartSound, entity, target)
{
    public uint StartTime;

    public bool Loop;

    internal override bool Start(uint now)
    {
        SetEndTime();
        ThornSoundEntity? entity = Entity as ThornSoundEntity;
        return entity?.Control != null && entity.Control.StartSound(this, now);
    }

    internal override bool Update(uint now) => IsRunning(now);

    internal override void Stop()
    {
        (Entity as ThornSoundEntity)?.Control?.StopSound();
    }
}
