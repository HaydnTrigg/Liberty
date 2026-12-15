namespace Liberty.Client.Bases;

public class ThornSoundReference : ThornComponent
{
    public override void Stop()
    {
        ReferencedEntity = null;
    }

    public override int GetInstance()
    {
        if (ReferencedEntity != null)
        {
            return ReferencedEntity.GetInstance();
        }
        return -1;
    }

    public override void StopSound()
    {
    }

    public override void SetPosition(Vector position)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.SetPosition(position);
            return;
        }
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.SetOrientation(orientation);
            return;
        }
    }

    public override void GetPosition(ref Vector position)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.GetPosition(ref position);
            return;
        }
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.GetOrientation(ref orientation);
            return;
        }
    }

    public ThornComponent? ReferencedEntity;

    public ThornSoundReference(Csys csys, ThornScript script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        ReferencedEntity = ScriptSequenceController.Instance.Find(global::Liberty.Engine.Thorn.ThornEntityType.Sound, entity.Label);
        if (ReferencedEntity == null)
        {
            GameLog.Warning($"invalid sound reference to name {entity.Label}");
        }
    }

    public override bool StartSound(global::Liberty.Engine.Thorn.ThornSoundEvent sound, uint time)
    {
        return true;
    }

    public override void SetAttenuation(float attenuation)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.SetAttenuation(attenuation);
            return;
        }
    }

    public override void SetProperties(global::Liberty.Engine.Thorn.ThornAudioProperties properties, global::Liberty.Engine.Thorn.PropertySet<global::Liberty.Engine.Thorn.AudioPropertyIndex> propertyMask)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.SetProperties(properties, propertyMask);
            return;
        }
    }

    public override void GetProperties(ref global::Liberty.Engine.Thorn.ThornAudioProperties properties, global::Liberty.Engine.Thorn.PropertySet<global::Liberty.Engine.Thorn.AudioPropertyIndex> propertyMask)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.GetProperties(ref properties, propertyMask);
            return;
        }
    }
}
