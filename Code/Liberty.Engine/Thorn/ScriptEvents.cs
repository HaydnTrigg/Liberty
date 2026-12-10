using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Files.Ini;

namespace Liberty.Engine.Thorn;

internal sealed class MotionEvent() : TypedEvent<ThornMotionEvent>(ThornEventType.StartMotion)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();
        CompoundEntity? entity = Find<CompoundEntity>(entities, Entity1);
        return entity?.CompoundControl != null && entity.CompoundControl.StartMotion(data);
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => IsRunning(now);

    public override bool Stop(List<ScriptEntity> entities)
    {
        Find<CompoundEntity>(entities, Entity1)?.CompoundControl?.StopMotion(data);
        return false;
    }

    protected override void SetProperties(ThornMotionEvent motion)
    {
        data.Heading = motion.Heading;
        data.Overlay = motion.Overlay;
        data.StartTime = motion.StartTime;
        data.TimeScale = motion.TimeScale;
        data.StartTransform = motion.StartTransform;
        data.TransitionDuration = motion.TransitionDuration;
        data.TranslationScale = motion.TranslationScale;
        data.Weight = motion.Weight;
        data.ScriptName = motion.ScriptName;
        data.LockedBone = motion.LockedBone;
    }

    protected override void ClearProperties()
    {
        data.Heading = -1.0f;
        data.Overlay = false;
        data.StartTime = 0.0f;
        data.TimeScale = 1.0f;
        data.StartTransform = null;
        data.TransitionDuration = 0.0f;
        data.TranslationScale = 1.0f;
        data.Weight = 1.0f;
        data.ScriptName = null;
        data.LockedBone = null;
    }
}

internal sealed class IKEvent() : TypedEvent<ThornIKEvent>(ThornEventType.StartIK)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();
        CompoundEntity? entity = Find<CompoundEntity>(entities, Entity1);
        ScriptEntity? target = Find<ScriptEntity>(entities, Entity2);
        if (entity != null && target != null && entity.IKControl != null)
        {
            Aim(entity, target, out Vector position, out Matrix3 orientation);
            return entity.IKControl.StartIK(data, position, orientation);
        }
        return false;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        CompoundEntity? entity = Find<CompoundEntity>(entities, Entity1);
        ScriptEntity? target = Find<ScriptEntity>(entities, Entity2);
        if (entity != null && target != null && entity.IKControl != null)
        {
            Aim(entity, target, out Vector position, out Matrix3 orientation);
            entity.IKControl.UpdateIK(data, position, orientation);
        }
        return IsRunning(now);
    }

    public override bool Stop(List<ScriptEntity> entities)
    {
        CompoundEntity? entity = Find<CompoundEntity>(entities, Entity1);
        ScriptEntity? target = Find<ScriptEntity>(entities, Entity2);
        if (entity != null && target != null && entity.IKControl != null)
        {
            entity.IKControl.StopIK(data);
        }
        return false;
    }

    protected override void SetProperties(ThornIKEvent ik)
    {
        data.IKId = (uint)Id;
        data.CountToRoot = ik.CountToRoot;
        data.Up = ik.Up;
        data.Front = ik.Front;
        data.DampingFactor = ik.DampingFactor;
        data.PointAt = ik.PointAt;
        data.MoveTo = ik.MoveTo;
        data.TransitionDuration = ik.TransitionDuration;
        data.EndEffector = ik.EndEffector;
        data.TargetPart = ik.TargetPart;
        data.TargetType = ik.TargetType;
    }

    protected override void ClearProperties()
    {
        data.IKId = (uint)Id;
        data.CountToRoot = 0;
        data.Up = Axis.Y;
        data.Front = Axis.NegativeZ;
        data.DampingFactor = 1.0f;
        data.PointAt = false;
        data.MoveTo = false;
        data.TransitionDuration = 1.0f;
        data.EndEffector = null;
        data.TargetPart = null;
        data.TargetType = ThornTarget.Root;
    }

    private void Aim(CompoundEntity entity, ScriptEntity targetEntity, out Vector position, out Matrix3 orientation)
    {
        if (entity.CompoundControl != null)
        {
            entity.CompoundControl.GetPartTransform(ThornTarget.Part, data.EndEffector, ref data.EndEffectorTransform);
            if (Scene != null)
            {
                data.EndEffectorTransform = Scene.Transform.Inverse() * data.EndEffectorTransform;
            }
        }

        Transform target = Transform.Identity;
        target.Translation = targetEntity.GetPosition();
        GetPartTransform(targetEntity, data.TargetType, data.TargetPart, ref target);

        position = target.Translation;
        orientation = Matrix3.Identity;
        ThornUtil.ComputeOrientation(ref orientation, target.Translation - data.EndEffectorTransform.Translation, (uint)data.Front,
            (uint)data.Up, Scene);

        if (Scene != null)
        {
            position = Scene.Transform * position;
            orientation = Scene.Transform.Orientation * orientation;
        }
    }
}

internal sealed class SoundEvent() : TypedEvent<ThornSoundEvent>(ThornEventType.StartSound)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();
        SoundEntity? entity = Find<SoundEntity>(entities, Entity1);
        return entity?.SoundControl != null && entity.SoundControl.StartSound(data, now);
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => IsRunning(now);

    public override bool Stop(List<ScriptEntity> entities)
    {
        Find<SoundEntity>(entities, Entity1)?.SoundControl?.StopSound(data);
        return false;
    }

    protected override void SetProperties(ThornSoundEvent sound) => data.StartTime = sound.StartTime;

    protected override void ClearProperties() => data.StartTime = 0;
}

internal sealed class UserEvent() : TypedEvent<ThornUserEvent>(ThornEventType.UserEvent)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();
        ScriptEntity? entity = Find<ScriptEntity>(entities, Entity1);
        return entity?.UserEventControl != null && entity.UserEventControl.StartUserEvent(data);
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => IsRunning(now);

    public override bool Stop(List<ScriptEntity> entities)
    {
        Find<ScriptEntity>(entities, Entity1)?.UserEventControl?.StopUserEvent(data);
        return false;
    }

    protected override void SetProperties(ThornUserEvent user) => data.Unknown2C = user.Unknown2C;

    protected override void ClearProperties() => data.Unknown2C = 0;
}

internal sealed class SetCameraEvent() : TypedEvent<ThornSetCameraEvent>(ThornEventType.SetCamera)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        CameraEntity? monitor = Find<CameraEntity>(entities, Entity1);
        CameraEntity? camera = Find<CameraEntity>(entities, Entity2);
        if (monitor != null && camera != null)
        {
            if (camera.AddLink(monitor))
            {
                monitor.RemoveLinks();
                monitor.AddLink(camera);
            }

            if (camera.CameraControl != null)
            {
                camera.CameraControl.GetHFov(ref camera.Props.HFov);
                camera.CameraControl.GetVToHAspectRatio(ref camera.Props.HvAspect);
                camera.CameraControl.GetNearPlaneDistance(ref camera.Props.NearPlane);
                camera.CameraControl.GetFarPlaneDistance(ref camera.Props.FarPlane);
            }

            monitor.SetProperties(camera.Props);
            monitor.SetPosition(camera.GetPosition());
            monitor.SetOrientation(camera.GetOrientation());
        }
        return false;
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => false;

    protected override void SetProperties(ThornSetCameraEvent setCamera)
    {
    }

    protected override void ClearProperties()
    {
    }
}

internal sealed class ConnectHardpointsEvent() : TypedEvent<ThornConnectHardpointsEvent>(ThornEventType.ConnectHardpoints)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();
        CompoundEntity? entity = Find<CompoundEntity>(entities, Entity1);
        return entity?.CompoundControl != null && entity.CompoundControl.ConnectHardpoints(data);
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => IsRunning(now);

    public override bool Stop(List<ScriptEntity> entities)
    {
        Find<CompoundEntity>(entities, Entity1)?.CompoundControl?.DisconnectHardpoints(data);
        return false;
    }

    protected override void SetProperties(ThornConnectHardpointsEvent connect)
    {
        data.Hardpoint = connect.Hardpoint;
        data.ParentHardpoint = connect.ParentHardpoint;
    }

    protected override void ClearProperties()
    {
        data.Hardpoint = null;
        data.ParentHardpoint = null;
    }
}

internal sealed class SubSceneEvent() : TypedEvent<ThornSubSceneEvent>(ThornEventType.StartSubScene)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();
        SceneEntity? entity = Find<SceneEntity>(entities, Entity1);
        return entity?.ScriptControl != null && entity.ScriptControl.StartScript(unchecked((uint)CNumbers.LegacyFtol(data.StartTime)));
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => IsRunning(now);

    public override bool Stop(List<ScriptEntity> entities)
    {
        Find<SceneEntity>(entities, Entity1)?.ScriptControl?.StopScript();
        return false;
    }

    protected override void SetProperties(ThornSubSceneEvent subScene) => data.StartTime = subScene.StartTime;

    protected override void ClearProperties() => data.StartTime = 0.0f;
}

internal sealed class PSysEvent() : TypedEvent<ThornPSysEvent>(ThornEventType.StartPSys)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        PSysEntity? entity = Find<PSysEntity>(entities, Entity1);
        return entity?.PSysControl != null && entity.PSysControl.StartPSys();
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => IsRunning(now);

    public override bool Stop(List<ScriptEntity> entities)
    {
        Find<PSysEntity>(entities, Entity1)?.PSysControl?.StopPSys();
        return false;
    }

    protected override void SetProperties(ThornPSysEvent psys)
    {
    }

    protected override void ClearProperties()
    {
    }
}

internal sealed class SubtitleEvent() : TypedEvent<ThornSubtitleEvent>(ThornEventType.Subtitle)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        GetControl(entities)?.StartSubtitle(data.StringId);
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities) => IsRunning(now);

    public override bool Stop(List<ScriptEntity> entities)
    {
        GetControl(entities)?.StopSubtitle(data.StringId);
        return false;
    }

    protected override void SetProperties(ThornSubtitleEvent subtitle) => data.StringId = subtitle.StringId;

    protected override void ClearProperties()
    {
    }

    private ISubtitleControl? GetControl(List<ScriptEntity> entities)
    {
        ScriptEntity? entity = Find<ScriptEntity>(entities, Entity1);
        return entity?.Type switch
        {
            ThornEntityType.Deformable => (entity as CompoundEntity)?.SubtitleControl,
            ThornEntityType.Camera or ThornEntityType.Monitor => (entity as CameraEntity)?.SubtitleControl,
            ThornEntityType.Sound => (entity as SoundEntity)?.SubtitleControl,
            ThornEntityType.Scene => (entity as SceneEntity)?.SubtitleControl,
            _ => null,
        };
    }
}

internal sealed class PathAnimEvent() : TypedEvent<ThornPathAnimEvent>(ThornEventType.StartPathAnimation)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();
        data.Length = data.StopPercent - data.StartPercent;
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        ScriptEntity? entity = Find<ScriptEntity>(entities, Entity1);
        MotionPathEntity? path = Find<MotionPathEntity>(entities, Entity2);
        if (entity != null && path?.MotionPath != null)
        {
            float percent = GetPathPercent(now);

            Vector position = entity.GetPosition();
            Matrix3 orientation = entity.GetOrientation();

            if ((data.Flags & ThornFlags.UpdatePosition) != 0)
            {
                Vector pathPosition = default;
                if (path.MotionPath.GetPosition(percent, ref pathPosition))
                {
                    Transform pathTransform = Transform.Identity;
                    pathTransform.Orientation = path.GetOrientation();
                    pathTransform.Translation = path.GetPosition();
                    position = pathTransform * (pathPosition + data.Offset);
                }
            }

            if ((data.Flags & ThornFlags.UpdateOrientation) != 0)
            {
                if ((data.Flags & ThornFlags.LookAtEntity) != 0)
                {
                    Vector direction = default;
                    if (path.MotionPath.GetTangent(percent, ref direction))
                    {
                        Transform pathTransform = Transform.Identity;
                        pathTransform.Orientation = path.GetOrientation();
                        direction = pathTransform.Rotate(direction);
                        ThornUtil.ComputeOrientation(ref orientation, direction, (uint)data.Front, (uint)data.Up, Scene);
                    }
                }
                else
                {
                    Quaternion pathOrientation = default;
                    if (path.MotionPath.GetOrientation(percent, ref pathOrientation))
                    {
                        orientation = path.GetOrientation() * new Matrix3(pathOrientation);
                    }
                }
            }

            entity.SetOrientation(orientation);
            entity.SetPosition(position);
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornPathAnimEvent path)
    {
        data.StartPercent = path.StartPercent;
        data.StopPercent = path.StopPercent;
        data.Length = path.Length;
        data.Offset = path.Offset;
        data.Up = path.Up;
        data.Front = path.Front;
    }

    protected override void ClearProperties()
    {
        data.StartPercent = 0.0f;
        data.StopPercent = 1.0f;
        data.Length = 1.0f;
        data.Offset = default;
        data.Up = Axis.Y;
        data.Front = Axis.NegativeZ;
    }

    private float GetPathPercent(uint now)
    {
        if (data.Length != 0.0f)
        {
            uint elapsed = now - data.EventTime;
            float percent = (float)elapsed / data.Duration;
            if (data.ParamCurve != null)
            {
                percent = data.PCurvePeriod > 0 ? data.ParamCurve.EvaluateStep((int)elapsed, data.PCurvePeriod) :
                    data.ParamCurve.Evaluate(percent);
            }
            return percent * data.Length + data.StartPercent;
        }
        return 1.0f;
    }
}

internal sealed class SpatialPropertyAnimEvent() : TypedEvent<ThornSpatialPropertyAnimEvent>(ThornEventType.StartSpatialPropertyAnimation)
{
    private ThornSpatialProperties startProps = new();
    private float lastPercent;
    private float axisAngle;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        axisAngle = 0.0f;

        if (Find<ScriptEntity>(entities, Entity1) is ScriptEntity entity)
        {
            startProps.Transform.Translation = entity.GetPosition();
            startProps.Transform.Orientation = entity.GetOrientation();
            startProps.Orientation = new Quaternion(entity.GetOrientation());
        }

        if (Entity2 != ThornEntity.InvalidIndex && Find<ScriptEntity>(entities, Entity2) is ScriptEntity target)
        {
            data.TargetProps.Transform.Translation = target.GetPosition();
        }

        lastPercent = 0.0f;
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        if (data.PropertyMask != 0)
        {
            float percent = GetPercent(now);
            float step = GetStep(percent, ref lastPercent);

            if (Find<ScriptEntity>(entities, Entity1) is ScriptEntity entity)
            {
                startProps.Transform.Translation = entity.GetPosition();
                startProps.Orientation = new Quaternion(entity.GetOrientation());

                if (Entity2 != ThornEntity.InvalidIndex && Find<ScriptEntity>(entities, Entity2) is ScriptEntity target)
                {
                    data.TargetProps.Transform.Translation = target.GetPosition();
                    data.TargetProps.Orientation = new Quaternion(target.GetOrientation());

                    Transform part = Transform.Identity;
                    if (GetPartTransform(target, data.TargetType, data.TargetPart, ref part))
                    {
                        data.TargetProps.Transform = part;
                        data.TargetProps.Orientation = new Quaternion(data.TargetProps.Transform.Orientation);
                    }
                }

                if ((data.PropertyMask & (1u << (int)SpatialPropertyIndex.Position)) != 0)
                {
                    entity.SetPosition(Interpolate(startProps.Transform.Translation, data.TargetProps.Transform.Translation, step));
                }

                if ((data.PropertyMask & (1u << (int)SpatialPropertyIndex.Orientation)) != 0)
                {
                    entity.SetOrientation(new Matrix3(Quaternion.Slerp(startProps.Orientation, data.TargetProps.Orientation, step)));
                }

                if ((data.PropertyMask & (1u << (int)SpatialPropertyIndex.AxisRotation)) != 0)
                {
                    float angle = percent * data.AxisRotationAngle - axisAngle;
                    axisAngle += angle;

                    Matrix3 rotation = Matrix3.Identity;

                    bool local = true;
                    switch (data.AxisRotationAxis)
                    {
                        case Axis.X:
                        case Axis.NegativeX:
                            local = data.AxisRotationAxis == Axis.NegativeX;
                            rotation.XRotateLeft(angle * MathConstants.DegreesToRadians);
                            break;
                        case Axis.Y:
                        case Axis.NegativeY:
                            local = data.AxisRotationAxis == Axis.NegativeY;
                            rotation.YRotateLeft(angle * MathConstants.DegreesToRadians);
                            break;
                        case Axis.Z:
                        case Axis.NegativeZ:
                            local = data.AxisRotationAxis == Axis.NegativeZ;
                            rotation.ZRotateLeft(angle * MathConstants.DegreesToRadians);
                            break;
                    }

                    entity.SetOrientation(local ? new Matrix3(startProps.Orientation) * rotation : rotation * new Matrix3(startProps.Orientation));
                }
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornSpatialPropertyAnimEvent spatial)
    {
        data.PropertyMask = spatial.PropertyMask;
        data.TargetProps.Transform = spatial.TargetProps.Transform;
        data.TargetProps.Orientation = (data.Flags & ThornFlags.QuaternionOrientation) != 0 ? spatial.TargetProps.Orientation :
            new Quaternion(spatial.TargetProps.Transform.Orientation);
        data.TargetPart = spatial.TargetPart;
        data.TargetType = spatial.TargetType;
        data.AxisRotationAngle = spatial.AxisRotationAngle;
        data.AxisRotationAxis = spatial.AxisRotationAxis;
        axisAngle = 0.0f;
    }

    protected override void ClearProperties()
    {
        data.PropertyMask = 0;
        data.TargetPart = null;
        data.TargetType = ThornTarget.Root;
        data.AxisRotationAngle = 0.0f;
        data.AxisRotationAxis = Axis.Y;
        axisAngle = 0.0f;
    }
}

internal sealed class AttachEntityEvent() : TypedEvent<ThornAttachEntityEvent>(ThornEventType.AttachEntity)
{
    private Transform offsetTransform = Transform.Identity;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();

        ScriptEntity? entity = Find<ScriptEntity>(entities, Entity1);
        ScriptEntity? targetEntity = Find<ScriptEntity>(entities, Entity2);
        if (entity != null && targetEntity != null)
        {
            Transform target = GetTarget(targetEntity);
            Transform transform = Transform.Identity;
            transform.Translation = entity.GetPosition();
            transform.Orientation = entity.GetOrientation();
            offsetTransform = target.Inverse() * transform;
        }
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        ScriptEntity? entity = Find<ScriptEntity>(entities, Entity1);
        ScriptEntity? targetEntity = Find<ScriptEntity>(entities, Entity2);
        if (entity != null && targetEntity != null)
        {
            Transform target = GetTarget(targetEntity);
            uint flags = data.Flags;

            if ((flags & ThornFlags.ParentChild) != 0)
            {
                Transform transform = target * offsetTransform;
                if ((flags & ThornFlags.UpdatePosition) != 0)
                {
                    entity.SetPosition(transform.Translation);
                }
                if ((flags & ThornFlags.UpdateOrientation) != 0)
                {
                    entity.SetOrientation(transform.Orientation);
                }
            }
            else
            {
                if ((flags & ThornFlags.UpdatePosition) != 0)
                {
                    entity.SetPosition(target.Translation + GetOffset(target));
                }

                if ((flags & ThornFlags.UpdateOrientation) != 0)
                {
                    if ((flags & ThornFlags.OrientationRelative) != 0)
                    {
                        Transform transform = target * offsetTransform;
                        entity.SetOrientation(transform.Orientation);
                    }
                    else
                    {
                        entity.SetOrientation(target.Orientation);
                    }
                }
                else if ((flags & ThornFlags.LookAtEntity) != 0)
                {
                    Vector lookAt = target.Translation + GetOffset(target);
                    Vector direction = lookAt - entity.GetPosition();
                    if (direction.MagnitudeSquared() != 0.0f)
                    {
                        Matrix3 orientation = Matrix3.Identity;
                        ThornUtil.ComputeOrientation(ref orientation, direction, (uint)data.Front, (uint)data.Up, Scene);
                        entity.SetOrientation(orientation);
                    }
                }
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornAttachEntityEvent attach)
    {
        data.Offset = attach.Offset;
        data.TargetType = attach.TargetType;
        data.Up = attach.Up;
        data.Front = attach.Front;
        data.TargetPart = attach.TargetPart;
    }

    protected override void ClearProperties()
    {
        data.Offset = default;
        data.TargetType = ThornTarget.Root;
        data.Up = Axis.Y;
        data.Front = Axis.NegativeZ;
        data.TargetPart = null;
    }

    private Transform GetTarget(ScriptEntity targetEntity)
    {
        Transform target = Transform.Identity;
        target.Translation = targetEntity.GetPosition();
        target.Orientation = targetEntity.GetOrientation();
        GetPartTransform(targetEntity, data.TargetType, data.TargetPart, ref target);
        return target;
    }

    private Vector GetOffset(in Transform target) =>
        (data.Flags & ThornFlags.EntityRelative) != 0 ? target.Rotate(data.Offset) : data.Offset;
}

internal sealed class FloorHeightAnimEvent() : TypedEvent<ThornFloorHeightAnimEvent>(ThornEventType.StartFloorHeightAnimation)
{
    private float startHeight;
    private float lastPercent;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        if (Find<CompoundEntity>(entities, Entity1, ThornEntityType.Deformable) is CompoundEntity entity)
        {
            if (entity.CompoundControl != null)
            {
                entity.CompoundControl.GetFloorHeight(ref startHeight);
            }
            else
            {
                startHeight = entity.FloorHeight = entity.CompoundData.FloorHeight;
            }
        }

        if (Entity2 != ThornEntity.InvalidIndex && Find<ScriptEntity>(entities, Entity2) is ScriptEntity target)
        {
            data.FloorHeight = target.GetPosition().Y;
        }

        lastPercent = 0.0f;
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        float percent = GetPercent(now);
        float step = GetStep(percent, ref lastPercent);

        if (Find<CompoundEntity>(entities, Entity1) is CompoundEntity entity)
        {
            if (entity.CompoundControl != null)
            {
                entity.CompoundControl.GetFloorHeight(ref startHeight);
            }
            else
            {
                startHeight = entity.FloorHeight;
            }

            if (Entity2 != ThornEntity.InvalidIndex && Find<ScriptEntity>(entities, Entity2) is ScriptEntity target)
            {
                data.FloorHeight = target.GetPosition().Y;

                Transform part = Transform.Identity;
                if (GetPartTransform(target, data.TargetType, data.TargetPart, ref part))
                {
                    data.FloorHeight = part.Translation.Y;
                }
            }

            if (entity.CompoundControl != null)
            {
                float height = Interpolate(startHeight, data.FloorHeight, step);
                entity.CompoundControl.SetFloorHeight(height);
                entity.FloorHeight = height;
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornFloorHeightAnimEvent floor)
    {
        data.FloorHeight = floor.FloorHeight;
        data.TargetPart = floor.TargetPart;
        data.TargetType = floor.TargetType;
    }

    protected override void ClearProperties()
    {
        data.TargetPart = null;
        data.TargetType = ThornTarget.Root;
    }
}

internal sealed class LightPropertyAnimEvent() : TypedEvent<ThornLightPropertyAnimEvent>(ThornEventType.StartLightPropertyAnimation)
{
    private ThornLightProperties startProps;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        if (Find<LightEntity>(entities, Entity1, ThornEntityType.Light) is LightEntity light)
        {
            startProps = light.GetProperties();
        }
        else if (Find<SceneEntity>(entities, Entity1, ThornEntityType.Scene) is SceneEntity scene)
        {
            startProps = default;
            startProps.Color = scene.GetAmbient();
        }
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        if (data.PropertyMask != 0)
        {
            ThornLightProperties target = data.TargetProps;
            if (Entity2 != ThornEntity.InvalidIndex)
            {
                if (Find<LightEntity>(entities, Entity2, ThornEntityType.Light) is LightEntity targetLight)
                {
                    target = targetLight.GetProperties();
                }
                else if (Find<SceneEntity>(entities, Entity2, ThornEntityType.Scene) is SceneEntity targetScene)
                {
                    target.Color = targetScene.GetAmbient();
                }
            }

            if (Find<ScriptEntity>(entities, Entity1) != null)
            {
                float percent = GetPercent(now);

                LightEntity? light = Find<LightEntity>(entities, Entity1, ThornEntityType.Light);
                SceneEntity? scene = Find<SceneEntity>(entities, Entity1, ThornEntityType.Scene);

                ThornLightProperties props = default;
                if (light != null)
                {
                    props = light.Props;
                }
                else if (scene != null)
                {
                    props.Color = scene.Props.Ambient;
                }

                Animate(ref props, target, percent);

                if (light != null)
                {
                    light.SetProperties(props);
                }
                else if (scene != null)
                {
                    SceneEntityProperties sceneProps = scene.Props;
                    sceneProps.Ambient = props.Color;
                    scene.SetProperties(sceneProps, true);
                }
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornLightPropertyAnimEvent light)
    {
        data.PropertyMask = light.PropertyMask;
        data.TargetProps = light.TargetProps;
    }

    protected override void ClearProperties() => data.PropertyMask = 0;

    private void Animate(ref ThornLightProperties props, in ThornLightProperties target, float percent)
    {
        uint mask = data.PropertyMask;
        ref readonly D3DLight from = ref startProps.D3DLight;
        ref readonly D3DLight to = ref target.D3DLight;
        ref D3DLight light = ref props.D3DLight;

        if ((mask & (1u << (int)LightPropertyIndex.Range)) != 0)
        {
            light.Range = Interpolate(from.Range, to.Range, percent);
        }
        if ((mask & (1u << (int)LightPropertyIndex.Cutoff)) != 0)
        {
            light.Phi = Interpolate(from.Phi, to.Phi, percent);
        }
        if ((mask & (1u << (int)LightPropertyIndex.Type)) != 0 && percent >= 1.0f)
        {
            light.Type = to.Type;
        }
        if ((mask & (1u << (int)LightPropertyIndex.Theta)) != 0)
        {
            light.Theta = Interpolate(from.Theta, to.Theta, percent);
        }
        if ((mask & (1u << (int)LightPropertyIndex.Specular)) != 0)
        {
            light.Specular.R = Interpolate(from.Specular.R, to.Specular.R, percent);
            light.Specular.G = Interpolate(from.Specular.G, to.Specular.G, percent);
            light.Specular.B = Interpolate(from.Specular.B, to.Specular.B, percent);
        }
        if ((mask & (1u << (int)LightPropertyIndex.Ambient)) != 0)
        {
            light.Ambient.R = Interpolate(from.Ambient.R, to.Ambient.R, percent);
            light.Ambient.G = Interpolate(from.Ambient.G, to.Ambient.G, percent);
            light.Ambient.B = Interpolate(from.Ambient.B, to.Ambient.B, percent);
        }
        if ((mask & (1u << (int)LightPropertyIndex.Diffuse)) != 0)
        {
            light.Diffuse.R = Interpolate(from.Diffuse.R, to.Diffuse.R, percent);
            light.Diffuse.G = Interpolate(from.Diffuse.G, to.Diffuse.G, percent);
            light.Diffuse.B = Interpolate(from.Diffuse.B, to.Diffuse.B, percent);
        }
        if ((mask & (1u << (int)LightPropertyIndex.Attenuation)) != 0)
        {
            light.Attenuation0 = Interpolate(from.Attenuation0, to.Attenuation0, percent);
            light.Attenuation1 = Interpolate(from.Attenuation1, to.Attenuation1, percent);
            light.Attenuation2 = Interpolate(from.Attenuation2, to.Attenuation2, percent);
        }
        if ((mask & (1u << (int)LightPropertyIndex.Color)) != 0)
        {
            props.Color.R = Interpolate(startProps.Color.R, target.Color.R, percent);
            props.Color.G = Interpolate(startProps.Color.G, target.Color.G, percent);
            props.Color.B = Interpolate(startProps.Color.B, target.Color.B, percent);
        }
        if ((mask & (1u << (int)LightPropertyIndex.Infinite)) != 0 && percent >= 1.0f)
        {
            props.Infinite = target.Infinite;
        }
        if ((mask & (1u << (int)LightPropertyIndex.Direction)) != 0)
        {
            props.Direction = Interpolate(startProps.Direction, target.Direction, percent);
        }
        if ((mask & (1u << (int)LightPropertyIndex.On)) != 0 && percent >= 1.0f)
        {
            props.On = target.On;
        }
    }
}

internal sealed class CameraPropertyAnimEvent() : TypedEvent<ThornCameraPropertyAnimEvent>(ThornEventType.StartCameraPropertyAnimation)
{
    private ThornCameraProperties startProps;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        if (Find<CameraEntity>(entities, Entity1, ThornEntityType.Camera) is CameraEntity camera)
        {
            startProps = FetchProperties(camera);
        }
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        if (data.PropertyMask != 0)
        {
            ThornCameraProperties target = data.TargetProps;
            if (Entity2 != ThornEntity.InvalidIndex && Find<CameraEntity>(entities, Entity2, ThornEntityType.Camera) is CameraEntity other)
            {
                target = FetchProperties(other);
            }

            if (Find<CameraEntity>(entities, Entity1) is CameraEntity camera)
            {
                float percent = GetPercent(now);
                uint mask = data.PropertyMask;
                ThornCameraProperties props = camera.Props;

                if ((mask & (1u << (int)CameraPropertyIndex.HFov)) != 0)
                {
                    props.HFov = Interpolate(startProps.HFov, target.HFov, percent);
                }
                if ((mask & (1u << (int)CameraPropertyIndex.Aspect)) != 0)
                {
                    props.HvAspect = Interpolate(startProps.HvAspect, target.HvAspect, percent);
                }
                if ((mask & (1u << (int)CameraPropertyIndex.Near)) != 0)
                {
                    props.NearPlane = Interpolate(startProps.NearPlane, target.NearPlane, percent);
                }
                if ((mask & (1u << (int)CameraPropertyIndex.Far)) != 0)
                {
                    props.FarPlane = Interpolate(startProps.FarPlane, target.FarPlane, percent);
                }

                camera.SetProperties(props);
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornCameraPropertyAnimEvent camera)
    {
        data.PropertyMask = camera.PropertyMask;
        data.TargetProps = camera.TargetProps;
    }

    protected override void ClearProperties() => data.PropertyMask = 0;

    private static ThornCameraProperties FetchProperties(CameraEntity camera)
    {
        if (camera.CameraControl != null)
        {
            camera.CameraControl.GetHFov(ref camera.Props.HFov);
            camera.CameraControl.GetNearPlaneDistance(ref camera.Props.NearPlane);
            camera.CameraControl.GetFarPlaneDistance(ref camera.Props.FarPlane);
            camera.CameraControl.GetVToHAspectRatio(ref camera.Props.HvAspect);
        }
        return camera.Props;
    }
}

internal sealed class AudioPropertyAnimEvent() : TypedEvent<ThornAudioPropertyAnimEvent>(ThornEventType.StartAudioPropertyAnimation)
{
    private ThornAudioProperties startProps;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        if (Find<SoundEntity>(entities, Entity1, ThornEntityType.Sound) is SoundEntity sound)
        {
            startProps = sound.GetProperties();
        }
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        if (data.PropertyMask != 0)
        {
            ThornAudioProperties target = data.TargetProps;
            if (Entity2 != ThornEntity.InvalidIndex && Find<SoundEntity>(entities, Entity2, ThornEntityType.Sound) is SoundEntity other)
            {
                target = other.Props;
            }

            if (Find<SoundEntity>(entities, Entity1) is SoundEntity sound)
            {
                float percent = GetPercent(now);
                uint mask = data.PropertyMask;
                ThornAudioProperties props = sound.Props;

                if ((mask & (1u << (int)AudioPropertyIndex.Attenuation)) != 0)
                {
                    props.Attenuation = Interpolate(startProps.Attenuation, target.Attenuation, percent);
                }
                if ((mask & (1u << (int)AudioPropertyIndex.Pan)) != 0)
                {
                    props.Pan = Interpolate(startProps.Pan, target.Pan, percent);
                }
                if ((mask & (1u << (int)AudioPropertyIndex.DMin)) != 0)
                {
                    props.DMin = Interpolate(startProps.DMin, target.DMin, percent);
                }
                if ((mask & (1u << (int)AudioPropertyIndex.DMax)) != 0)
                {
                    props.DMax = Interpolate(startProps.DMax, target.DMax, percent);
                }
                if ((mask & (1u << (int)AudioPropertyIndex.AIn)) != 0)
                {
                    props.AIn = Interpolate(startProps.AIn, target.AIn, percent);
                }
                if ((mask & (1u << (int)AudioPropertyIndex.AOut)) != 0)
                {
                    props.AOut = Interpolate(startProps.AOut, target.AOut, percent);
                }
                if ((mask & (1u << (int)AudioPropertyIndex.AtOut)) != 0)
                {
                    props.AtOut = Interpolate(startProps.AtOut, target.AtOut, percent);
                }
                if ((mask & (1u << (int)AudioPropertyIndex.RMix)) != 0)
                {
                    props.RMix = Interpolate(startProps.RMix, target.RMix, percent);
                }

                sound.SetProperties(props);
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornAudioPropertyAnimEvent audio)
    {
        data.PropertyMask = audio.PropertyMask;
        data.TargetProps = audio.TargetProps;
    }

    protected override void ClearProperties()
    {
        data.PropertyMask = 0;
        data.TargetProps.Attenuation = 0.0f;
        data.TargetProps.Pan = 0.0f;
        data.TargetProps.DMin = 50.0f;
        data.TargetProps.DMax = 1000.0f;
        data.TargetProps.AIn = 360;
        data.TargetProps.AOut = 360;
        data.TargetProps.AtOut = 0.0f;
        data.TargetProps.RMix = 0.0f;
    }
}

internal sealed class PSysPropertyAnimEvent() : TypedEvent<ThornPSysPropertyAnimEvent>(ThornEventType.StartPSysPropertyAnimation)
{
    private float startSParam;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        if (Find<PSysEntity>(entities, Entity1, ThornEntityType.PSys) is PSysEntity psys)
        {
            psys.PSysControl?.GetSParam(ref psys.SParam);
            startSParam = psys.SParam;
        }
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        if (data.PropertyMask != 0)
        {
            float target = data.SParam;
            if (Entity2 != ThornEntity.InvalidIndex && Find<PSysEntity>(entities, Entity2, ThornEntityType.PSys) is PSysEntity other)
            {
                target = other.SParam;
            }

            if (Find<ScriptEntity>(entities, Entity1) != null)
            {
                float percent = GetPercent(now);
                if (Find<PSysEntity>(entities, Entity1, ThornEntityType.PSys) is PSysEntity psys)
                {
                    float value = psys.SParam;
                    if ((data.PropertyMask & 1) != 0)
                    {
                        value = Interpolate(startSParam, target, percent);
                    }
                    psys.SetSParam(value);
                }
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornPSysPropertyAnimEvent psys)
    {
        data.PropertyMask = psys.PropertyMask;
        data.SParam = psys.SParam;
    }

    protected override void ClearProperties()
    {
        data.PropertyMask = 0;
        data.SParam = 0.0f;
    }
}

internal sealed class FogPropertyAnimEvent() : TypedEvent<ThornFogPropertyAnimEvent>(ThornEventType.StartFogPropertyAnimation)
{
    private ThornFogProperties startProps;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        if (Find<SceneEntity>(entities, Entity1, ThornEntityType.Scene) is SceneEntity scene)
        {
            scene.FogControl?.GetFogProperties(ref scene.Props.Fog);
            startProps = scene.Props.Fog;
        }
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        if (data.PropertyMask != 0 && Find<ScriptEntity>(entities, Entity1) != null)
        {
            ref readonly ThornFogProperties target = ref data.TargetProps;
            float percent = GetPercent(now);
            uint mask = data.PropertyMask;

            if (Find<SceneEntity>(entities, Entity1, ThornEntityType.Scene) is SceneEntity scene)
            {
                SceneEntityProperties props = scene.Props;

                if (percent >= 1.0f)
                {
                    if ((mask & (1u << (int)FogPropertyIndex.On)) != 0)
                    {
                        props.Fog.FogOn = target.FogOn;
                    }
                    if ((mask & (1u << (int)FogPropertyIndex.Table)) != 0)
                    {
                        props.Fog.FogTable = target.FogTable;
                    }
                    if ((mask & (1u << (int)FogPropertyIndex.Mode)) != 0)
                    {
                        props.Fog.FogMode = target.FogMode;
                    }
                }

                if ((mask & (1u << (int)FogPropertyIndex.Start)) != 0)
                {
                    props.Fog.FogStart = Interpolate(startProps.FogStart, target.FogStart, percent);
                }
                if ((mask & (1u << (int)FogPropertyIndex.End)) != 0)
                {
                    props.Fog.FogEnd = Interpolate(startProps.FogEnd, target.FogEnd, percent);
                }
                if ((mask & (1u << (int)FogPropertyIndex.Density)) != 0)
                {
                    props.Fog.FogDensity = Interpolate(startProps.FogDensity, target.FogDensity, percent);
                }
                if ((mask & (1u << (int)FogPropertyIndex.Color)) != 0)
                {
                    props.Fog.FogColor.R = Interpolate(startProps.FogColor.R, target.FogColor.R, percent);
                    props.Fog.FogColor.G = Interpolate(startProps.FogColor.G, target.FogColor.G, percent);
                    props.Fog.FogColor.B = Interpolate(startProps.FogColor.B, target.FogColor.B, percent);
                }

                scene.SetProperties(props, false);
                scene.SetFog(mask);
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornFogPropertyAnimEvent fog)
    {
        data.PropertyMask = fog.PropertyMask;
        data.TargetProps = fog.TargetProps;
    }

    protected override void ClearProperties() => data.PropertyMask = 0;
}

internal sealed class ReverbPropertyAnimEvent() : TypedEvent<ThornReverbPropertyAnimEvent>(ThornEventType.StartReverbPropertyAnimation)
{
    private ThornReverbProperties startProps;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        if (Find<SceneEntity>(entities, Entity1, ThornEntityType.Scene) is SceneEntity scene)
        {
            if (scene.ReverbControl != null)
            {
                scene.ReverbControl.GetReverb(ref startProps.Environment, ref startProps.Volume, ref startProps.Decay,
                    ref startProps.Damping);
            }
            else
            {
                startProps.Environment = 0;
                startProps.Volume = 0.0f;
                startProps.Decay = 1.0f;
                startProps.Damping = 1.0f;
            }
        }
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        if (data.PropertyMask != 0 && Find<ScriptEntity>(entities, Entity1) != null)
        {
            ref readonly ThornReverbProperties target = ref data.TargetProps;
            float percent = GetPercent(now, false);
            uint mask = data.PropertyMask;

            SceneEntity? scene = Find<SceneEntity>(entities, Entity1, ThornEntityType.Scene);
            if (scene?.ReverbControl != null)
            {
                ThornReverbProperties props = startProps;

                if (percent >= 1.0f && (mask & (1u << (int)ReverbPropertyIndex.Environment)) != 0)
                {
                    props.Environment = target.Environment;
                }
                if ((mask & (1u << (int)ReverbPropertyIndex.Volume)) != 0)
                {
                    props.Volume = Interpolate(startProps.Volume, target.Volume, percent);
                }
                if ((mask & (1u << (int)ReverbPropertyIndex.Decay)) != 0)
                {
                    props.Decay = Interpolate(startProps.Decay, target.Decay, percent);
                }
                if ((mask & (1u << (int)ReverbPropertyIndex.Damping)) != 0)
                {
                    props.Damping = Interpolate(startProps.Damping, target.Damping, percent);
                }

                scene.ReverbControl.SetReverb(props.Environment, props.Volume, props.Decay, props.Damping);
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornReverbPropertyAnimEvent reverb)
    {
        data.PropertyMask = reverb.PropertyMask;
        data.TargetProps = reverb.TargetProps;
    }

    protected override void ClearProperties() => data.PropertyMask = 0;
}
