namespace Liberty.Engine.Thorn;

public sealed class ThornAudioPropertyAnimationEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.StartAudioPropertyAnimation, entity, target)
{
    public PropertySet<AudioPropertyIndex> AnimatedProperties;

    public ThornAudioProperties TargetProperties = new()
    {
        MinimumDistance = 50.0f,
        MaximumDistance = 1000.0f,
        InsideConeAngle = 360,
        OutsideConeAngle = 360,
    };

    private ThornAudioProperties _startProperties;

    internal override bool Start(uint now)
    {
        if (Entity is ThornSoundEntity sound)
        {
            _startProperties = sound.GetProperties();
        }
        SetEndTime();
        return true;
    }

    internal override bool Update(uint now)
    {
        if (!AnimatedProperties.IsEmpty)
        {
            ThornAudioProperties target = TargetProperties;
            if (Target is ThornSoundEntity targetEntity)
            {
                target = targetEntity.Current;
            }

            if (Entity is ThornSoundEntity sound)
            {
                float percent = GetPercent(now);
                PropertySet<AudioPropertyIndex> mask = AnimatedProperties;
                ThornAudioProperties properties = sound.Current;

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
}
