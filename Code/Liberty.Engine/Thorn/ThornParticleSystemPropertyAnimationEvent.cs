namespace Liberty.Engine.Thorn;

public sealed class ThornParticleSystemPropertyAnimationEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.StartParticleSystemPropertyAnimation, entity, target)
{
    public bool AnimatesParameter;

    public float TargetParameter;

    private float _startParameter;

    internal override bool Start(uint now)
    {
        if (Entity is ThornParticleSystemEntity particleSystem)
        {
            if (particleSystem.Control != null)
            {
                particleSystem.CurrentParameter = particleSystem.Control.GetParticleSystemParameter(particleSystem.CurrentParameter);
            }
            _startParameter = particleSystem.CurrentParameter;
        }
        SetEndTime();
        return true;
    }

    internal override bool Update(uint now)
    {
        if (AnimatesParameter)
        {
            float target = TargetParameter;
            if (Target is ThornParticleSystemEntity targetEntity)
            {
                target = targetEntity.CurrentParameter;
            }

            if (Entity != null)
            {
                float percent = GetPercent(now);
                if (Entity is ThornParticleSystemEntity particleSystem)
                {
                    particleSystem.SetParameter(Interpolate(_startParameter, target, percent));
                }
            }
        }
        return IsRunning(now);
    }
}
