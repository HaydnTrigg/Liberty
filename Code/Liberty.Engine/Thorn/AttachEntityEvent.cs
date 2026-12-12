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
            ThornEventFlags flags = EventData.Flags;

            if ((flags & ThornEventFlags.ParentChild) != 0)
            {
                Transform entityTransform = target * _offsetTransform;
                if ((flags & ThornEventFlags.UpdatePosition) != 0)
                {
                    entity.SetPosition(entityTransform.Translation);
                }
                if ((flags & ThornEventFlags.UpdateOrientation) != 0)
                {
                    entity.SetOrientation(entityTransform.Orientation);
                }
            }
            else
            {
                if ((flags & ThornEventFlags.UpdatePosition) != 0)
                {
                    entity.SetPosition(target.Translation + GetOffset(target));
                }

                if ((flags & ThornEventFlags.UpdateOrientation) != 0)
                {
                    if ((flags & ThornEventFlags.OrientationRelative) != 0)
                    {
                        Transform entityTransform = target * _offsetTransform;
                        entity.SetOrientation(entityTransform.Orientation);
                    }
                    else
                    {
                        entity.SetOrientation(target.Orientation);
                    }
                }
                else if ((flags & ThornEventFlags.LookAtEntity) != 0)
                {
                    Vector lookAt = target.Translation + GetOffset(target);
                    Vector direction = lookAt - entity.GetPosition();
                    if (direction.MagnitudeSquared() != 0.0f)
                    {
                        Matrix3 orientation = Matrix3.Identity;
                        ThornUtilities.ComputeOrientation(ref orientation, direction, (uint)EventData.FrontAxis, (uint)EventData.UpAxis, Scene);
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
    }

    protected override void ClearProperties()
    {
        EventData.Offset = default;
        EventData.TargetType = ThornTarget.Root;
        EventData.UpAxis = Axis.Y;
        EventData.FrontAxis = Axis.NegativeZ;
        EventData.TargetPart = null;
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
        (EventData.Flags & ThornEventFlags.EntityRelative) != 0 ? target.Rotate(EventData.Offset) : EventData.Offset;
}
