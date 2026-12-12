using System.Collections.Generic;

namespace Liberty.Engine.Thorn;

internal sealed class CameraPropertyAnimationEvent() : TypedEvent<ThornCameraPropertyAnimationEvent>(ThornEventType.StartCameraPropertyAnimation)
{
    private ThornCameraProperties _startProperties;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        if (Find<CameraEntity>(entities, EntityIndex, ThornEntityType.Camera) is CameraEntity camera)
        {
            _startProperties = FetchProperties(camera);
        }
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        if (EventData.PropertyMask != 0)
        {
            ThornCameraProperties target = EventData.TargetProperties;
            if (TargetEntityIndex != ThornEntity.InvalidIndex && Find<CameraEntity>(entities, TargetEntityIndex, ThornEntityType.Camera) is CameraEntity targetEntity)
            {
                target = FetchProperties(targetEntity);
            }

            if (Find<CameraEntity>(entities, EntityIndex) is CameraEntity camera)
            {
                float percent = GetPercent(now);
                uint mask = EventData.PropertyMask;
                ThornCameraProperties properties = camera.Properties;

                if ((mask & (1u << (int)CameraPropertyIndex.HorizontalFov)) != 0)
                {
                    properties.HorizontalFov = Interpolate(_startProperties.HorizontalFov, target.HorizontalFov, percent);
                }
                if ((mask & (1u << (int)CameraPropertyIndex.Aspect)) != 0)
                {
                    properties.AspectRatio = Interpolate(_startProperties.AspectRatio, target.AspectRatio, percent);
                }
                if ((mask & (1u << (int)CameraPropertyIndex.Near)) != 0)
                {
                    properties.NearPlane = Interpolate(_startProperties.NearPlane, target.NearPlane, percent);
                }
                if ((mask & (1u << (int)CameraPropertyIndex.Far)) != 0)
                {
                    properties.FarPlane = Interpolate(_startProperties.FarPlane, target.FarPlane, percent);
                }

                camera.SetProperties(properties);
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornCameraPropertyAnimationEvent camera)
    {
        EventData.PropertyMask = camera.PropertyMask;
        EventData.TargetProperties = camera.TargetProperties;
    }

    protected override void ClearProperties() => EventData.PropertyMask = 0;

    private static ThornCameraProperties FetchProperties(CameraEntity camera)
    {
        if (camera.CameraControl != null)
        {
            camera.CameraControl.GetHorizontalFov(ref camera.Properties.HorizontalFov);
            camera.CameraControl.GetNearPlaneDistance(ref camera.Properties.NearPlane);
            camera.CameraControl.GetFarPlaneDistance(ref camera.Properties.FarPlane);
            camera.CameraControl.GetVToHAspectRatio(ref camera.Properties.AspectRatio);
        }
        return camera.Properties;
    }
}
