using System.Collections.Generic;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

internal sealed class SpatialPropertyAnimationEvent() : TypedEvent<ThornSpatialPropertyAnimationEvent>(ThornEventType.StartSpatialPropertyAnimation)
{
    private ThornSpatialProperties _startProperties = new();

    private float _lastPercent;

    private float _axisAngle;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        _axisAngle = 0.0f;

        if (Find<ScriptEntity>(entities, EntityIndex) is ScriptEntity entity)
        {
            _startProperties.Transform.Translation = entity.GetPosition();
            _startProperties.Transform.Orientation = entity.GetOrientation();
            _startProperties.Orientation = new Quaternion(entity.GetOrientation());
        }

        if (TargetEntityIndex != ThornEntity.InvalidIndex && Find<ScriptEntity>(entities, TargetEntityIndex) is ScriptEntity target)
        {
            EventData.TargetProperties.Transform.Translation = target.GetPosition();
        }

        _lastPercent = 0.0f;
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        if (!EventData.AnimatedProperties.IsEmpty)
        {
            float percent = GetPercent(now);
            float step = GetStep(percent, ref _lastPercent);

            if (Find<ScriptEntity>(entities, EntityIndex) is ScriptEntity entity)
            {
                _startProperties.Transform.Translation = entity.GetPosition();
                _startProperties.Orientation = new Quaternion(entity.GetOrientation());

                if (TargetEntityIndex != ThornEntity.InvalidIndex && Find<ScriptEntity>(entities, TargetEntityIndex) is ScriptEntity target)
                {
                    EventData.TargetProperties.Transform.Translation = target.GetPosition();
                    EventData.TargetProperties.Orientation = new Quaternion(target.GetOrientation());

                    Transform part = Transform.Identity;
                    if (GetPartTransform(target, EventData.TargetType, EventData.TargetPart, ref part))
                    {
                        EventData.TargetProperties.Transform = part;
                        EventData.TargetProperties.Orientation = new Quaternion(EventData.TargetProperties.Transform.Orientation);
                    }
                }

                if (EventData.AnimatedProperties.Contains(SpatialPropertyIndex.Position))
                {
                    entity.SetPosition(Interpolate(_startProperties.Transform.Translation, EventData.TargetProperties.Transform.Translation, step));
                }

                if (EventData.AnimatedProperties.Contains(SpatialPropertyIndex.Orientation))
                {
                    entity.SetOrientation(new Matrix3(Quaternion.Slerp(_startProperties.Orientation, EventData.TargetProperties.Orientation, step)));
                }

                if (EventData.AnimatedProperties.Contains(SpatialPropertyIndex.AxisRotation))
                {
                    float stepAngle = percent * EventData.AxisRotationAngle - _axisAngle;
                    _axisAngle += stepAngle;

                    Matrix3 rotation = Matrix3.Identity;
                    bool aroundOwnAxis = true;
                    switch (EventData.AxisRotationAxis)
                    {
                        case Axis.X:
                        case Axis.NegativeX:
                            aroundOwnAxis = EventData.AxisRotationAxis == Axis.NegativeX;
                            rotation.XRotateLeft(stepAngle * MathConstants.DegreesToRadians);
                            break;
                        case Axis.Y:
                        case Axis.NegativeY:
                            aroundOwnAxis = EventData.AxisRotationAxis == Axis.NegativeY;
                            rotation.YRotateLeft(stepAngle * MathConstants.DegreesToRadians);
                            break;
                        case Axis.Z:
                        case Axis.NegativeZ:
                            aroundOwnAxis = EventData.AxisRotationAxis == Axis.NegativeZ;
                            rotation.ZRotateLeft(stepAngle * MathConstants.DegreesToRadians);
                            break;
                    }

                    entity.SetOrientation(aroundOwnAxis ? new Matrix3(_startProperties.Orientation) * rotation : rotation * new Matrix3(_startProperties.Orientation));
                }
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornSpatialPropertyAnimationEvent spatial)
    {
        EventData.AnimatedProperties = spatial.AnimatedProperties;
        EventData.QuaternionOrientation = spatial.QuaternionOrientation;
        EventData.TargetProperties.Transform = spatial.TargetProperties.Transform;
        EventData.TargetProperties.Orientation = EventData.QuaternionOrientation ? spatial.TargetProperties.Orientation :
            new Quaternion(spatial.TargetProperties.Transform.Orientation);
        EventData.TargetPart = spatial.TargetPart;
        EventData.TargetType = spatial.TargetType;
        EventData.AxisRotationAngle = spatial.AxisRotationAngle;
        EventData.AxisRotationAxis = spatial.AxisRotationAxis;
        _axisAngle = 0.0f;
    }

    protected override void ClearProperties()
    {
        EventData.AnimatedProperties = default;
        EventData.QuaternionOrientation = false;
        EventData.TargetPart = null;
        EventData.TargetType = ThornTargetType.Root;
        EventData.AxisRotationAngle = 0.0f;
        EventData.AxisRotationAxis = Axis.Y;
        _axisAngle = 0.0f;
    }
}
