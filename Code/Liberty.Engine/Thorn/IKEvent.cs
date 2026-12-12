using System.Collections.Generic;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

internal sealed class IKEvent() : TypedEvent<ThornIKEvent>(ThornEventType.StartIK)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();
        CompoundEntity? entity = Find<CompoundEntity>(entities, EntityIndex);
        ScriptEntity? target = Find<ScriptEntity>(entities, TargetEntityIndex);
        if (entity != null && target != null && entity.IKControl != null)
        {
            Aim(entity, target, out Vector position, out Matrix3 orientation);
            return entity.IKControl.StartIK(EventData, position, orientation);
        }
        return false;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        CompoundEntity? entity = Find<CompoundEntity>(entities, EntityIndex);
        ScriptEntity? target = Find<ScriptEntity>(entities, TargetEntityIndex);
        if (entity != null && target != null && entity.IKControl != null)
        {
            Aim(entity, target, out Vector position, out Matrix3 orientation);
            entity.IKControl.UpdateIK(EventData, position, orientation);
        }
        return IsRunning(now);
    }

    public override void Stop(List<ScriptEntity> entities)
    {
        CompoundEntity? entity = Find<CompoundEntity>(entities, EntityIndex);
        ScriptEntity? target = Find<ScriptEntity>(entities, TargetEntityIndex);
        if (entity != null && target != null && entity.IKControl != null)
        {
            entity.IKControl.StopIK(EventData);
        }
    }

    protected override void SetProperties(ThornIKEvent ikEvent)
    {
        EventData.IKId = (uint)Id;
        EventData.CountToRoot = ikEvent.CountToRoot;
        EventData.UpAxis = ikEvent.UpAxis;
        EventData.FrontAxis = ikEvent.FrontAxis;
        EventData.DampingFactor = ikEvent.DampingFactor;
        EventData.PointAt = ikEvent.PointAt;
        EventData.MoveTo = ikEvent.MoveTo;
        EventData.TransitionDuration = ikEvent.TransitionDuration;
        EventData.EndEffector = ikEvent.EndEffector;
        EventData.TargetPart = ikEvent.TargetPart;
        EventData.TargetType = ikEvent.TargetType;
    }

    protected override void ClearProperties()
    {
        EventData.IKId = (uint)Id;
        EventData.CountToRoot = 0;
        EventData.UpAxis = Axis.Y;
        EventData.FrontAxis = Axis.NegativeZ;
        EventData.DampingFactor = 1.0f;
        EventData.PointAt = false;
        EventData.MoveTo = false;
        EventData.TransitionDuration = 1.0f;
        EventData.EndEffector = null;
        EventData.TargetPart = null;
        EventData.TargetType = ThornTarget.Root;
    }

    private void Aim(CompoundEntity entity, ScriptEntity targetEntity, out Vector position, out Matrix3 orientation)
    {
        if (entity.CompoundControl != null)
        {
            entity.CompoundControl.GetPartTransform(ThornTarget.Part, EventData.EndEffector, ref EventData.EndEffectorTransform);
            if (Scene != null)
            {
                EventData.EndEffectorTransform = Scene.Transform.Inverse() * EventData.EndEffectorTransform;
            }
        }

        Transform target = Transform.Identity;
        target.Translation = targetEntity.GetPosition();
        GetPartTransform(targetEntity, EventData.TargetType, EventData.TargetPart, ref target);

        position = target.Translation;
        orientation = Matrix3.Identity;
        ThornUtilities.ComputeOrientation(ref orientation, target.Translation - EventData.EndEffectorTransform.Translation, (uint)EventData.FrontAxis,
            (uint)EventData.UpAxis, Scene);

        if (Scene != null)
        {
            position = Scene.Transform * position;
            orientation = Scene.Transform.Orientation * orientation;
        }
    }
}
