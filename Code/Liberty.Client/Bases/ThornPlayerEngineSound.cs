namespace Liberty.Client.Bases;

public class ThornPlayerEngineSound : ThornComponent
{
    public override int GetInstance()
    {
        return -1;
    }

    public float Attenuation;

    public ThornPlayerEngineSound(Csys csys, ThornScript script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        Attenuation = 0;
    }

    public override void Stop()
    {
        ShipObject? ship = ShipObject.GetPlayer();
        if (ship != null)
        {
            ship.StopEngineSounds();
        }
    }

    public override bool StartSound(global::Liberty.Engine.Thorn.ThornSoundEvent sound, uint time)
    {
        ShipObject? ship = ShipObject.GetPlayer();
        if (ship != null)
        {
            ship.StartEngineSounds();
        }
        return true;
    }

    public override void StopSound()
    {
        ShipObject? ship = ShipObject.GetPlayer();
        if (ship != null)
        {
            ship.StopEngineSounds();
        }
    }

    public override void SetAttenuation(float attenuation)
    {
        this.Attenuation = attenuation;
        ShipObject? ship = ShipObject.GetPlayer();
        if (ship != null)
        {
            ship.SetEngineSoundVolume(attenuation);
        }
    }

    public override void SetProperties(global::Liberty.Engine.Thorn.ThornAudioProperties properties, global::Liberty.Engine.Thorn.PropertySet<global::Liberty.Engine.Thorn.AudioPropertyIndex> propertyMask)
    {
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.Attenuation))
        {
            SetAttenuation(properties.Attenuation);
        }
    }

    public override void GetProperties(ref global::Liberty.Engine.Thorn.ThornAudioProperties properties, global::Liberty.Engine.Thorn.PropertySet<global::Liberty.Engine.Thorn.AudioPropertyIndex> propertyMask)
    {
        if (propertyMask.Contains(global::Liberty.Engine.Thorn.AudioPropertyIndex.Attenuation))
        {
            properties.Attenuation = Attenuation;
        }
    }
}
