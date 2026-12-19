namespace Liberty.Engine.Thorn;

public sealed class ThornParticleSystemEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.StartParticleSystem, entity, target)
{
    internal override bool Start(uint now)
    {
        ThornParticleSystemEntity? entity = Entity as ThornParticleSystemEntity;
        return entity?.Control != null && entity.Control.StartParticleSystem();
    }

    internal override bool Update(uint now) => IsRunning(now);

    internal override void Stop()
    {
        (Entity as ThornParticleSystemEntity)?.Control?.StopParticleSystem();
    }
}
