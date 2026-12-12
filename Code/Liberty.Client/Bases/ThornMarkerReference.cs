namespace Liberty.Client.Bases;

public class ThornMarkerReference : ThornComponent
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

    public ThornMarkerReference(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        ReferencedEntity = null;
    }
}
