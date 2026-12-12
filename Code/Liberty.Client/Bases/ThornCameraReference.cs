namespace Liberty.Client.Bases;

public class ThornCameraReference : ThornComponent
{
    public override void Stop()
    {
        ReferencedEntity = null;
    }

    public ThornComponent? ReferencedEntity;

    public ThornCameraReference(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        ReferencedEntity = null;
    }

    public override int GetInstance()
    {
        if (ReferencedEntity != null)
        {
            return ReferencedEntity.GetInstance();
        }
        ReportInvalidReference(Label);
        return -1;
    }

    public override void SetPosition(Vector position)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.SetPosition(position);
            return;
        }
        ReportInvalidReference(Label);
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.SetOrientation(orientation);
            return;
        }
        ReportInvalidReference(Label);
    }

    public override void GetPosition(ref Vector position)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.GetPosition(ref position);
            return;
        }
        ReportInvalidReference(Label);
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.GetOrientation(ref orientation);
            return;
        }
        ReportInvalidReference(Label);
    }

    public override void SetHorizontalFov(float fov)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.SetHorizontalFov(fov);
            return;
        }
        ReportInvalidReference(Label);
    }

    public override void SetNearPlaneDistance(float distance)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.SetNearPlaneDistance(distance);
            return;
        }
        ReportInvalidReference(Label);
    }

    public override void SetFarPlaneDistance(float distance)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.SetFarPlaneDistance(distance);
            return;
        }
        ReportInvalidReference(Label);
    }

    public override void GetHorizontalFov(ref float fov)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.GetHorizontalFov(ref fov);
            return;
        }
        ReportInvalidReference(Label);
    }

    public override void GetNearPlaneDistance(ref float distance)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.GetNearPlaneDistance(ref distance);
            return;
        }
        ReportInvalidReference(Label);
    }

    public override void GetFarPlaneDistance(ref float distance)
    {
        if (ReferencedEntity != null)
        {
            ReferencedEntity.GetFarPlaneDistance(ref distance);
            return;
        }
        ReportInvalidReference(Label);
    }

    internal static void ReportInvalidReference(string? label)
    {
        GameLog.Error($"Using invalid camera reference {label}");
    }
}
