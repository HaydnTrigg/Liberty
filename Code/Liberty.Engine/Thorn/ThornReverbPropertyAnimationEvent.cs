using Liberty.Platform;

namespace Liberty.Engine.Thorn;

public sealed class ThornReverbPropertyAnimationEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.StartReverbPropertyAnimation, entity, target)
{
    public PropertySet<ReverbPropertyIndex> AnimatedProperties;

    public ThornReverbProperties TargetProperties;

    private ThornReverbProperties _startProperties;

    internal override bool Start(uint now)
    {
        if (Entity is ThornSceneEntity { EntityType: ThornEntityType.Scene } scene)
        {
            if (scene.ReverbControl != null)
            {
                _startProperties = scene.ReverbControl.GetReverb(_startProperties);
            }
            else
            {
                _startProperties.Environment = EaxEnvironment.Generic;
                _startProperties.Volume = 0.0f;
                _startProperties.Decay = 1.0f;
                _startProperties.Damping = 1.0f;
            }
        }
        SetEndTime();
        return true;
    }

    internal override bool Update(uint now)
    {
        if (!AnimatedProperties.IsEmpty)
        {
            ref readonly ThornReverbProperties target = ref TargetProperties;
            float percent = GetPercent(now, false);
            PropertySet<ReverbPropertyIndex> mask = AnimatedProperties;

            if (Entity is ThornSceneEntity { EntityType: ThornEntityType.Scene, ReverbControl: ThornControl reverb })
            {
                ThornReverbProperties properties = _startProperties;

                if (percent >= 1.0f && mask.Contains(ReverbPropertyIndex.Environment))
                {
                    properties.Environment = target.Environment;
                }
                if (mask.Contains(ReverbPropertyIndex.Volume))
                {
                    properties.Volume = Interpolate(_startProperties.Volume, target.Volume, percent);
                }
                if (mask.Contains(ReverbPropertyIndex.Decay))
                {
                    properties.Decay = Interpolate(_startProperties.Decay, target.Decay, percent);
                }
                if (mask.Contains(ReverbPropertyIndex.Damping))
                {
                    properties.Damping = Interpolate(_startProperties.Damping, target.Damping, percent);
                }

                reverb.SetReverb(properties.Environment, properties.Volume, properties.Decay, properties.Damping);
            }
        }
        return IsRunning(now);
    }
}
