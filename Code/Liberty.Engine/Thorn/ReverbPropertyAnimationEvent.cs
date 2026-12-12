using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

internal sealed class ReverbPropertyAnimationEvent() : TypedEvent<ThornReverbPropertyAnimationEvent>(ThornEventType.StartReverbPropertyAnimation)
{
    private ThornReverbProperties _startProperties;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        if (Find<SceneEntity>(entities, EntityIndex, ThornEntityType.Scene) is SceneEntity scene)
        {
            if (scene.ReverbControl != null)
            {
                scene.ReverbControl.GetReverb(ref _startProperties.Environment, ref _startProperties.Volume, ref _startProperties.Decay,
                    ref _startProperties.Damping);
            }
            else
            {
                _startProperties.Environment = 0;
                _startProperties.Volume = 0.0f;
                _startProperties.Decay = 1.0f;
                _startProperties.Damping = 1.0f;
            }
        }
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        if (EventData.PropertyMask != 0 && Find<ScriptEntity>(entities, EntityIndex) != null)
        {
            ref readonly ThornReverbProperties target = ref EventData.TargetProperties;
            float percent = GetPercent(now, false);
            uint mask = EventData.PropertyMask;

            SceneEntity? scene = Find<SceneEntity>(entities, EntityIndex, ThornEntityType.Scene);
            if (scene?.ReverbControl != null)
            {
                ThornReverbProperties properties = _startProperties;

                if (percent >= 1.0f && (mask & (1u << (int)ReverbPropertyIndex.Environment)) != 0)
                {
                    properties.Environment = target.Environment;
                }
                if ((mask & (1u << (int)ReverbPropertyIndex.Volume)) != 0)
                {
                    properties.Volume = Interpolate(_startProperties.Volume, target.Volume, percent);
                }
                if ((mask & (1u << (int)ReverbPropertyIndex.Decay)) != 0)
                {
                    properties.Decay = Interpolate(_startProperties.Decay, target.Decay, percent);
                }
                if ((mask & (1u << (int)ReverbPropertyIndex.Damping)) != 0)
                {
                    properties.Damping = Interpolate(_startProperties.Damping, target.Damping, percent);
                }

                scene.ReverbControl.SetReverb(properties.Environment, properties.Volume, properties.Decay, properties.Damping);
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornReverbPropertyAnimationEvent reverb)
    {
        EventData.PropertyMask = reverb.PropertyMask;
        EventData.TargetProperties = reverb.TargetProperties;
    }

    protected override void ClearProperties() => EventData.PropertyMask = 0;
}
