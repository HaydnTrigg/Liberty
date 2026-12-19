using System.Collections.Generic;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public sealed class ThornCameraEntity : ThornEntity
{
    public ThornCameraProperties Properties = new() { HorizontalFov = 60.0f, NearPlane = 0.1f, FarPlane = 100000.0f, AspectRatio = 4.0f / 3.0f };

    internal ThornCameraProperties Current;

    private readonly List<ThornCameraEntity> _links = [];

    internal override void Initialize() => Current = Properties;

    internal override void SetPosition(in Vector position)
    {
        base.SetPosition(position);
        if (EntityType != ThornEntityType.Monitor)
        {
            foreach (ThornCameraEntity link in _links)
            {
                link.SetPosition(position);
            }
        }
    }

    internal override void SetOrientation(in Matrix3 orientation)
    {
        base.SetOrientation(orientation);
        if (EntityType != ThornEntityType.Monitor)
        {
            foreach (ThornCameraEntity link in _links)
            {
                link.SetOrientation(orientation);
            }
        }
    }

    internal void SetProperties(in ThornCameraProperties properties)
    {
        Current = properties;
        if (Control != null)
        {
            Control.SetHorizontalFov(Current.HorizontalFov);
            Control.SetVToHAspectRatio();
            Control.SetNearPlaneDistance(Current.NearPlane);
            Control.SetFarPlaneDistance(Current.FarPlane);
        }
        if (EntityType != ThornEntityType.Monitor)
        {
            foreach (ThornCameraEntity link in _links)
            {
                link.SetProperties(Current);
            }
        }
    }

    internal bool AddLink(ThornCameraEntity entity)
    {
        if (_links.Contains(entity))
        {
            return false;
        }
        _links.Add(entity);
        return true;
    }

    internal void RemoveLinks()
    {
        ThornCameraEntity[] links = [.. _links];
        _links.Clear();
        foreach (ThornCameraEntity link in links)
        {
            link._links.Remove(this);
        }
    }

    public override void Release()
    {
        RemoveLinks();
        base.Release();
    }
}
