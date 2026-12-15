using System.Collections.Generic;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

internal sealed class AttachEntityEvent() : TypedEvent<ThornAttachEntityEvent>(ThornEventType.AttachEntity)
{
    private Transform _offsetTransform = Transform.Identity;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();

        ScriptEntity? entity = Find<ScriptEntity>(entities, EntityIndex);
        ScriptEntity? targetEntity = Find<ScriptEntity>(entities, TargetEntityIndex);
        if (entity != null && targetEntity != null)
        {
            Transform target = GetTarget(targetEntity);
            Transform entityTransform = Transform.Identity;
            entityTransform.Translation = entity.GetPosition();
            entityTransform.Orientation = entity.GetOrientation();
            _offsetTransform = target.Inverse() * entityTransform;
        }
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        ScriptEntity? entity = Find<ScriptEntity>(entities, EntityIndex);
        ScriptEntity? targetEntity = Find<ScriptEntity>(entities, TargetEntityIndex);
        if (entity != null && targetEntity != null)
        {
            Transform target = GetTarget(targetEntity);
            if (EventData.ParentChild)
            {
                Transform entityTransform = target * _offsetTransform;
                if (EventData.UpdatePosition)
                {
                    entity.SetPosition(entityTransform.Translation);
                }
                if (EventData.UpdateOrientation)
                {
                    entity.SetOrientation(entityTransform.Orientation);
                }
            }
            else
            {
                if (EventData.UpdatePosition)
                {
                    entity.SetPosition(target.Translation + GetOffset(target));
                }

                if (EventData.UpdateOrientation)
                {
                    if (EventData.OrientationRelative)
                    {
                        Transform entityTransform = target * _offsetTransform;
                        entity.SetOrientation(entityTransform.Orientation);
                    }
                    else
                    {
                        entity.SetOrientation(target.Orientation);
                    }
                }
                else if (EventData.LookAtEntity)
                {
                    Vector lookAt = target.Translation + GetOffset(target);
                    Vector direction = lookAt - entity.GetPosition();
                    if (direction.MagnitudeSquared() != 0.0f)
                    {
                        Matrix3 orientation = Matrix3.Identity;
                        ThornUtilities.ComputeOrientation(ref orientation, direction, EventData.FrontAxis, EventData.UpAxis, Scene);
                        entity.SetOrientation(orientation);
                    }
                }
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornAttachEntityEvent attach)
    {
        EventData.Offset = attach.Offset;
        EventData.TargetType = attach.TargetType;
        EventData.UpAxis = attach.UpAxis;
        EventData.FrontAxis = attach.FrontAxis;
        EventData.TargetPart = attach.TargetPart;
        EventData.UpdatePosition = attach.UpdatePosition;
        EventData.UpdateOrientation = attach.UpdateOrientation;
        EventData.LookAtEntity = attach.LookAtEntity;
        EventData.EntityRelative = attach.EntityRelative;
        EventData.ParentChild = attach.ParentChild;
        EventData.OrientationRelative = attach.OrientationRelative;
    }

    protected override void ClearProperties()
    {
        EventData.Offset = default;
        EventData.TargetType = ThornTargetType.Root;
        EventData.UpAxis = Axis.Y;
        EventData.FrontAxis = Axis.NegativeZ;
        EventData.TargetPart = null;
        EventData.UpdatePosition = false;
        EventData.UpdateOrientation = false;
        EventData.LookAtEntity = false;
        EventData.EntityRelative = false;
        EventData.ParentChild = false;
        EventData.OrientationRelative = false;
    }

    private Transform GetTarget(ScriptEntity targetEntity)
    {
        Transform target = Transform.Identity;
        target.Translation = targetEntity.GetPosition();
        target.Orientation = targetEntity.GetOrientation();
        GetPartTransform(targetEntity, EventData.TargetType, EventData.TargetPart, ref target);
        return target;
    }

    private Vector GetOffset(in Transform target) =>
        EventData.EntityRelative ? target.Rotate(EventData.Offset) : EventData.Offset;
}
