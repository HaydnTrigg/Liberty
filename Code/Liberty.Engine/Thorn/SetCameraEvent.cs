using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

internal sealed class SetCameraEvent() : TypedEvent<ThornSetCameraEvent>(ThornEventType.SetCamera)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        CameraEntity? monitor = Find<CameraEntity>(entities, EntityIndex);
        CameraEntity? camera = Find<CameraEntity>(entities, TargetEntityIndex);
        if (monitor != null && camera != null)
        {
            if (camera.AddLink(monitor))
            {
                monitor.RemoveLinks();
                monitor.AddLink(camera);
            }

            if (camera.CameraControl != null)
            {
                camera.CameraControl.GetHorizontalFov(ref camera.Properties.HorizontalFov);
                camera.CameraControl.GetVToHAspectRatio(ref camera.Properties.AspectRatio);
                camera.CameraControl.GetNearPlaneDistance(ref camera.Properties.NearPlane);
                camera.CameraControl.GetFarPlaneDistance(ref camera.Properties.FarPlane);
            }

            monitor.SetProperties(camera.Properties);
            monitor.SetPosition(camera.GetPosition());
            monitor.SetOrientation(camera.GetOrientation());
        }
        return false;
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => false;
}
