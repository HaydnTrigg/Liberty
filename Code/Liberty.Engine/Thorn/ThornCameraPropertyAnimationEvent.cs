namespace Liberty.Engine.Thorn;

public sealed class ThornCameraPropertyAnimationEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.StartCameraPropertyAnimation, entity, target)
{
    public PropertySet<CameraPropertyIndex> AnimatedProperties;

    public ThornCameraProperties TargetProperties;

    private ThornCameraProperties _startProperties;

    internal override bool Start(uint now)
    {
        if (Entity is ThornCameraEntity { EntityType: ThornEntityType.Camera } camera)
        {
            _startProperties = FetchProperties(camera);
        }
        SetEndTime();
        return true;
    }

    internal override bool Update(uint now)
    {
        if (!AnimatedProperties.IsEmpty)
        {
            ThornCameraProperties target = TargetProperties;
            if (Target is ThornCameraEntity { EntityType: ThornEntityType.Camera } targetEntity)
            {
                target = FetchProperties(targetEntity);
            }

            if (Entity is ThornCameraEntity camera)
            {
                float percent = GetPercent(now);
                PropertySet<CameraPropertyIndex> mask = AnimatedProperties;
                ThornCameraProperties properties = camera.Current;

                if (mask.Contains(CameraPropertyIndex.HorizontalFov))
                {
                    properties.HorizontalFov = Interpolate(_startProperties.HorizontalFov, target.HorizontalFov, percent);
                }
                if (mask.Contains(CameraPropertyIndex.Aspect))
                {
                    properties.AspectRatio = Interpolate(_startProperties.AspectRatio, target.AspectRatio, percent);
                }
                if (mask.Contains(CameraPropertyIndex.Near))
                {
                    properties.NearPlane = Interpolate(_startProperties.NearPlane, target.NearPlane, percent);
                }
                if (mask.Contains(CameraPropertyIndex.Far))
                {
                    properties.FarPlane = Interpolate(_startProperties.FarPlane, target.FarPlane, percent);
                }

                camera.SetProperties(properties);
            }
        }
        return IsRunning(now);
    }

    private static ThornCameraProperties FetchProperties(ThornCameraEntity camera)
    {
        if (camera.Control != null)
        {
            camera.Current.HorizontalFov = camera.Control.GetHorizontalFov(camera.Current.HorizontalFov);
            camera.Current.NearPlane = camera.Control.GetNearPlaneDistance(camera.Current.NearPlane);
            camera.Current.FarPlane = camera.Control.GetFarPlaneDistance(camera.Current.FarPlane);
            camera.Current.AspectRatio = camera.Control.GetVToHAspectRatio(camera.Current.AspectRatio);
        }
        return camera.Current;
    }
}
