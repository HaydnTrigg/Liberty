using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

internal sealed class ParticleSystemEvent() : TypedEvent<ThornParticleSystemEvent>(ThornEventType.StartParticleSystem)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        ParticleSystemEntity? entity = Find<ParticleSystemEntity>(entities, EntityIndex);
        return entity?.ParticleSystemControl != null && entity.ParticleSystemControl.StartParticleSystem();
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => IsRunning(now);

    public override void Stop(List<ScriptEntity> entities)
    {
        Find<ParticleSystemEntity>(entities, EntityIndex)?.ParticleSystemControl?.StopParticleSystem();
    }

    protected override void SetProperties(ThornParticleSystemEvent particleSystem)
    {
    }

    protected override void ClearProperties()
    {
    }
}
