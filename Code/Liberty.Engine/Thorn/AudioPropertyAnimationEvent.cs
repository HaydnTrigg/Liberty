using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

internal sealed class AudioPropertyAnimationEvent() : TypedEvent<ThornAudioPropertyAnimationEvent>(ThornEventType.StartAudioPropertyAnimation)
{
    private ThornAudioProperties _startProperties;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        if (Find<SoundEntity>(entities, EntityIndex, ThornEntityType.Sound) is SoundEntity sound)
        {
            _startProperties = sound.GetProperties();
        }
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        if (!EventData.AnimatedProperties.IsEmpty)
        {
            ThornAudioProperties target = EventData.TargetProperties;
            if (TargetEntityIndex != ThornEntity.InvalidIndex && Find<SoundEntity>(entities, TargetEntityIndex, ThornEntityType.Sound) is SoundEntity targetEntity)
            {
                target = targetEntity.Properties;
            }

            if (Find<SoundEntity>(entities, EntityIndex) is SoundEntity sound)
            {
                float percent = GetPercent(now);
                PropertySet<AudioPropertyIndex> mask = EventData.AnimatedProperties;
                ThornAudioProperties properties = sound.Properties;

                if (mask.Contains(AudioPropertyIndex.Attenuation))
                {
                    properties.Attenuation = Interpolate(_startProperties.Attenuation, target.Attenuation, percent);
                }
                if (mask.Contains(AudioPropertyIndex.Pan))
                {
                    properties.Pan = Interpolate(_startProperties.Pan, target.Pan, percent);
                }
                if (mask.Contains(AudioPropertyIndex.MinimumDistance))
                {
                    properties.MinimumDistance = Interpolate(_startProperties.MinimumDistance, target.MinimumDistance, percent);
                }
                if (mask.Contains(AudioPropertyIndex.MaximumDistance))
                {
                    properties.MaximumDistance = Interpolate(_startProperties.MaximumDistance, target.MaximumDistance, percent);
                }
                if (mask.Contains(AudioPropertyIndex.InsideConeAngle))
                {
                    properties.InsideConeAngle = Interpolate(_startProperties.InsideConeAngle, target.InsideConeAngle, percent);
                }
                if (mask.Contains(AudioPropertyIndex.OutsideConeAngle))
                {
                    properties.OutsideConeAngle = Interpolate(_startProperties.OutsideConeAngle, target.OutsideConeAngle, percent);
                }
                if (mask.Contains(AudioPropertyIndex.OutsideConeAttenuation))
                {
                    properties.OutsideConeAttenuation = Interpolate(_startProperties.OutsideConeAttenuation, target.OutsideConeAttenuation, percent);
                }
                if (mask.Contains(AudioPropertyIndex.ReverbMix))
                {
                    properties.ReverbMix = Interpolate(_startProperties.ReverbMix, target.ReverbMix, percent);
                }

                sound.SetProperties(properties);
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornAudioPropertyAnimationEvent audio)
    {
        EventData.AnimatedProperties = audio.AnimatedProperties;
        EventData.TargetProperties = audio.TargetProperties;
    }

    protected override void ClearProperties()
    {
        EventData.AnimatedProperties = default;
        EventData.TargetProperties.Attenuation = 0.0f;
        EventData.TargetProperties.Pan = 0.0f;
        EventData.TargetProperties.MinimumDistance = 50.0f;
        EventData.TargetProperties.MaximumDistance = 1000.0f;
        EventData.TargetProperties.InsideConeAngle = 360;
        EventData.TargetProperties.OutsideConeAngle = 360;
        EventData.TargetProperties.OutsideConeAttenuation = 0.0f;
        EventData.TargetProperties.ReverbMix = 0.0f;
    }
}
