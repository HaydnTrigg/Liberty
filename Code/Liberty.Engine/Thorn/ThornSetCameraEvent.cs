namespace Liberty.Engine.Thorn;

public sealed class ThornSetCameraEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.SetCamera, entity, target)
{
    internal override bool Start(uint now)
    {
        ThornCameraEntity? monitor = Entity as ThornCameraEntity;
        ThornCameraEntity? camera = Target as ThornCameraEntity;
        if (monitor != null && camera != null)
        {
            if (camera.AddLink(monitor))
            {
                monitor.RemoveLinks();
                monitor.AddLink(camera);
            }
            if (camera.Control != null)
            {
                camera.Current.HorizontalFov = camera.Control.GetHorizontalFov(camera.Current.HorizontalFov);
                camera.Current.AspectRatio = camera.Control.GetVToHAspectRatio(camera.Current.AspectRatio);
                camera.Current.NearPlane = camera.Control.GetNearPlaneDistance(camera.Current.NearPlane);
                camera.Current.FarPlane = camera.Control.GetFarPlaneDistance(camera.Current.FarPlane);
            }
            monitor.SetProperties(camera.Current);
            monitor.SetPosition(camera.GetPosition());
            monitor.SetOrientation(camera.GetOrientation());
        }
        return false;
    }

    internal override bool Update(uint now) => false;
}
