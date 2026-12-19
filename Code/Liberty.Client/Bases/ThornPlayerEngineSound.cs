using Liberty.Engine.Scene;
using Liberty.Engine.Thorn;

namespace Liberty.Client.Bases;

public class ThornPlayerEngineSound : ThornComponent
{
    public override EngineInstance? GetInstance() => null;

    public float Attenuation;

    public ThornPlayerEngineSound(Csys csys, ThornScript script, ThornEntity entity) : base(csys, script, entity) => Attenuation = 0;

    public override void Stop() => ShipObject.GetPlayer()?.StopEngineSounds();

    public override bool StartSound(ThornSoundEvent sound, uint time)
    {
        ShipObject.GetPlayer()?.StartEngineSounds();
        return true;
    }

    public override void StopSound() => ShipObject.GetPlayer()?.StopEngineSounds();

    public override void SetAttenuation(float attenuation)
    {
        this.Attenuation = attenuation;
        ShipObject.GetPlayer()?.SetEngineSoundVolume(attenuation);
    }

    public override void SetProperties(ThornAudioProperties properties, PropertySet<AudioPropertyIndex> propertyMask)
    {
        if (propertyMask.Contains(AudioPropertyIndex.Attenuation))
        {
            SetAttenuation(properties.Attenuation);
        }
    }

    public override ThornAudioProperties GetProperties(ThornAudioProperties properties, PropertySet<AudioPropertyIndex> propertyMask)
    {
        if (propertyMask.Contains(AudioPropertyIndex.Attenuation))
        {
            properties.Attenuation = Attenuation;
        }
        return properties;
    }
}
