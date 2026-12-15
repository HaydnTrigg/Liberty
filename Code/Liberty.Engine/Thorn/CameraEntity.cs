using System.Collections.Generic;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

internal sealed class CameraEntity : ScriptEntity
{
    private readonly ThornCameraEntity _data = new();

    public CameraEntity(ThornEntity entity) : base(entity)
    {
        _data.Properties.HorizontalFov = 60.0f;
        _data.Properties.NearPlane = 0.1f;
        _data.Properties.FarPlane = 100000.0f;
        _data.Properties.AspectRatio = 4.0f / 3.0f;

        SetData(entity);
        SetProperties(_data.Properties);

        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => _data;

    public ICameraControl? CameraControl { get; private set; }

    public List<CameraEntity> Links { get; } = [];

    public ThornCameraProperties Properties;

    public override void SetData(ThornEntity entity)
    {
        SetCommonData(entity);
        RemoveLinks();
        if (HasProperties(entity, ThornEntityType.Camera) && entity is ThornCameraEntity camera)
        {
            _data.Properties = camera.Properties;
        }
    }

    public override void SetPosition(in Vector position)
    {
        base.SetPosition(position);
        if (_data.EntityType != ThornEntityType.Monitor)
        {
            foreach (CameraEntity link in Links)
            {
                link.SetPosition(position);
            }
        }
    }

    public override void SetOrientation(in Matrix3 orientation)
    {
        base.SetOrientation(orientation);
        if (_data.EntityType != ThornEntityType.Monitor)
        {
            foreach (CameraEntity link in Links)
            {
                link.SetOrientation(orientation);
            }
        }
    }

    public void SetProperties(in ThornCameraProperties properties)
    {
        Properties = properties;
        if (CameraControl != null)
        {
            CameraControl.SetHorizontalFov(Properties.HorizontalFov);
            CameraControl.SetVToHAspectRatio();
            CameraControl.SetNearPlaneDistance(Properties.NearPlane);
            CameraControl.SetFarPlaneDistance(Properties.FarPlane);
        }
        if (_data.EntityType != ThornEntityType.Monitor)
        {
            foreach (CameraEntity link in Links)
            {
                link.SetProperties(Properties);
            }
        }
    }

    public bool AddLink(CameraEntity entity)
    {
        if (Links.Contains(entity))
        {
            return false;
        }
        Links.Add(entity);
        return true;
    }

    public void RemoveLinks()
    {
        CameraEntity[] links = [.. Links];
        Links.Clear();
        foreach (CameraEntity link in links)
        {
            link.Links.Remove(this);
        }
    }

    public override void Bind(IThornComponent component)
    {
        GeoControl = Query<IGeoTransformControl>(component);
        CameraControl = Query<ICameraControl>(component);
    }

    public override void Release()
    {
        RemoveLinks();
        CameraControl = null;
        GeoControl = null;
    }
}
