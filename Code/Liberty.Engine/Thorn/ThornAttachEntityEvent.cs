using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public sealed class ThornAttachEntityEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.AttachEntity, entity, target)
{
    public Vector Offset;

    public ThornTargetType TargetType;

    public Axis UpAxis = Axis.Y;

    public Axis FrontAxis = Axis.NegativeZ;

    public string? TargetPart;

    public bool UpdatePosition;

    public bool UpdateOrientation;

    public bool LookAtEntity;

    public bool EntityRelative;

    public bool ParentChild;

    public bool OrientationRelative;

    private Transform _offsetTransform = Transform.Identity;

    internal override bool Start(uint now)
    {
        SetEndTime();

        if (Target is ThornEntity targetEntity)
        {
            Transform target = GetTarget(targetEntity);
            Transform entityTransform = Transform.Identity;
            entityTransform.Translation = Entity.GetPosition();
            entityTransform.Orientation = Entity.GetOrientation();
            _offsetTransform = target.Inverse() * entityTransform;
        }
        return true;
    }

    internal override bool Update(uint now)
    {
        if (Target is ThornEntity targetEntity)
        {
            Transform target = GetTarget(targetEntity);
            if (ParentChild)
            {
                Transform entityTransform = target * _offsetTransform;
                if (UpdatePosition)
                {
                    Entity.SetPosition(entityTransform.Translation);
                }
                if (UpdateOrientation)
                {
                    Entity.SetOrientation(entityTransform.Orientation);
                }
            }
            else
            {
                if (UpdatePosition)
                {
                    Entity.SetPosition(target.Translation + GetOffset(target));
                }

                if (UpdateOrientation)
                {
                    if (OrientationRelative)
                    {
                        Transform entityTransform = target * _offsetTransform;
                        Entity.SetOrientation(entityTransform.Orientation);
                    }
                    else
                    {
                        Entity.SetOrientation(target.Orientation);
                    }
                }
                else if (LookAtEntity)
                {
                    Vector lookAt = target.Translation + GetOffset(target);
                    Vector direction = lookAt - Entity.GetPosition();
                    if (direction.MagnitudeSquared() != 0.0f)
                    {
                        Matrix3 orientation = Matrix3.Identity;
                        ThornUtilities.ComputeOrientation(ref orientation, direction, FrontAxis, UpAxis, Scene);
                        Entity.SetOrientation(orientation);
                    }
                }
            }
        }
        return IsRunning(now);
    }

    private Transform GetTarget(ThornEntity targetEntity)
    {
        Transform target = Transform.Identity;
        target.Translation = targetEntity.GetPosition();
        target.Orientation = targetEntity.GetOrientation();
        GetPartTransform(targetEntity, TargetType, TargetPart, ref target);
        return target;
    }

    private Vector GetOffset(in Transform target) =>
        EntityRelative ? target.Rotate(Offset) : Offset;
}
