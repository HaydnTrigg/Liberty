using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public sealed class ThornSpatialPropertyAnimationEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.StartSpatialPropertyAnimation, entity, target)
{
    public PropertySet<SpatialPropertyIndex> AnimatedProperties;

    public ThornSpatialProperties TargetProperties = new();

    public bool QuaternionOrientation;

    public float AxisRotationAngle;

    public Axis AxisRotationAxis = Axis.Y;

    public string? TargetPart;

    public ThornTargetType TargetType;

    private ThornSpatialProperties _startProperties = new();

    private float _lastPercent;

    private float _axisAngle;

    internal override bool Start(uint now)
    {
        _axisAngle = 0.0f;

        _startProperties.Transform.Translation = Entity.GetPosition();
        _startProperties.Transform.Orientation = Entity.GetOrientation();
        _startProperties.Orientation = new Quaternion(Entity.GetOrientation());

        if (Target is ThornEntity target)
        {
            TargetProperties.Transform.Translation = target.GetPosition();
        }

        _lastPercent = 0.0f;
        SetEndTime();
        return true;
    }

    internal override bool Update(uint now)
    {
        if (!AnimatedProperties.IsEmpty)
        {
            float percent = GetPercent(now);
            float step = GetStep(percent, ref _lastPercent);

            _startProperties.Transform.Translation = Entity.GetPosition();
            _startProperties.Orientation = new Quaternion(Entity.GetOrientation());

            if (Target is ThornEntity target)
            {
                TargetProperties.Transform.Translation = target.GetPosition();
                TargetProperties.Orientation = new Quaternion(target.GetOrientation());

                Transform part = Transform.Identity;
                if (GetPartTransform(target, TargetType, TargetPart, ref part))
                {
                    TargetProperties.Transform = part;
                    TargetProperties.Orientation = new Quaternion(TargetProperties.Transform.Orientation);
                }
            }

            if (AnimatedProperties.Contains(SpatialPropertyIndex.Position))
            {
                Entity.SetPosition(Interpolate(_startProperties.Transform.Translation, TargetProperties.Transform.Translation, step));
            }

            if (AnimatedProperties.Contains(SpatialPropertyIndex.Orientation))
            {
                Entity.SetOrientation(new Matrix3(Quaternion.Slerp(_startProperties.Orientation, TargetProperties.Orientation, step)));
            }

            if (AnimatedProperties.Contains(SpatialPropertyIndex.AxisRotation))
            {
                float stepAngle = percent * AxisRotationAngle - _axisAngle;
                _axisAngle += stepAngle;

                Matrix3 rotation = Matrix3.Identity;
                bool aroundOwnAxis = true;
                switch (AxisRotationAxis)
                {
                    case Axis.X:
                    case Axis.NegativeX:
                        aroundOwnAxis = AxisRotationAxis == Axis.NegativeX;
                        rotation.XRotateLeft(stepAngle * MathConstants.DegreesToRadians);
                        break;
                    case Axis.Y:
                    case Axis.NegativeY:
                        aroundOwnAxis = AxisRotationAxis == Axis.NegativeY;
                        rotation.YRotateLeft(stepAngle * MathConstants.DegreesToRadians);
                        break;
                    case Axis.Z:
                    case Axis.NegativeZ:
                        aroundOwnAxis = AxisRotationAxis == Axis.NegativeZ;
                        rotation.ZRotateLeft(stepAngle * MathConstants.DegreesToRadians);
                        break;
                }

                Entity.SetOrientation(aroundOwnAxis ? new Matrix3(_startProperties.Orientation) * rotation : rotation * new Matrix3(_startProperties.Orientation));
            }
        }
        return IsRunning(now);
    }
}
