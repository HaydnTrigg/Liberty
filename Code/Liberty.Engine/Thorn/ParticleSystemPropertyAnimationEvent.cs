using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

internal sealed class ParticleSystemPropertyAnimationEvent() : TypedEvent<ThornParticleSystemPropertyAnimationEvent>(ThornEventType.StartParticleSystemPropertyAnimation)
{
    private float _startParameter;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        if (Find<ParticleSystemEntity>(entities, EntityIndex, ThornEntityType.ParticleSystem) is ParticleSystemEntity particleSystem)
        {
            particleSystem.ParticleSystemControl?.GetParticleSystemParameter(ref particleSystem.Parameter);
            _startParameter = particleSystem.Parameter;
        }
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        if (EventData.PropertyMask != 0)
        {
            float target = EventData.TargetParameter;
            if (TargetEntityIndex != ThornEntity.InvalidIndex && Find<ParticleSystemEntity>(entities, TargetEntityIndex, ThornEntityType.ParticleSystem) is ParticleSystemEntity targetEntity)
            {
                target = targetEntity.Parameter;
            }

            if (Find<ScriptEntity>(entities, EntityIndex) != null)
            {
                float percent = GetPercent(now);
                if (Find<ParticleSystemEntity>(entities, EntityIndex, ThornEntityType.ParticleSystem) is ParticleSystemEntity particleSystem)
                {
                    float value = particleSystem.Parameter;
                    if ((EventData.PropertyMask & 1) != 0)
                    {
                        value = Interpolate(_startParameter, target, percent);
                    }
                    particleSystem.SetParameter(value);
                }
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornParticleSystemPropertyAnimationEvent particleSystem)
    {
        EventData.PropertyMask = particleSystem.PropertyMask;
        EventData.TargetParameter = particleSystem.TargetParameter;
    }

    protected override void ClearProperties()
    {
        EventData.PropertyMask = 0;
        EventData.TargetParameter = 0.0f;
    }
}
