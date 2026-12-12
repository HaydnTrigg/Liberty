namespace Liberty.Client.Bases;

public class ThornLightReference : ThornComponent
{
    public override void Stop()
    {
        ReferencedEntity = null;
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

    public ThornComponent? ReferencedEntity;

    public ThornLightReference(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        ReferencedEntity = ScriptSequenceController.Instance.Find(global::Liberty.Engine.Thorn.ThornEntityType.Light, entity.Label);
        if (ReferencedEntity == null)
        {
            GameLog.Warning($"invalid light reference to name {entity.Label}");
        }
    }

    public override int GetInstance()
    {
        if (ReferencedEntity != null)
        {
            return ReferencedEntity.GetInstance();
        }
        return -1;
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

    public override void SetOn(bool isOn)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.SetOn(isOn);
            return;
        }
    }

    public override void SetDirection(Vector direction)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.SetDirection(direction);
            return;
        }
    }

    public override void SetLight(global::Liberty.Engine.Thorn.D3DLight light)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.SetLight(light);
            return;
        }
    }

    public override void GetOn(ref bool isOn)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.GetOn(ref isOn);
            return;
        }
    }

    public override void GetDirection(ref Vector direction)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.GetDirection(ref direction);
            return;
        }
    }

    public override void GetLight(ref global::Liberty.Engine.Thorn.D3DLight light)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.GetLight(ref light);
            return;
        }
    }
}
