using System.Collections.Generic;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

internal sealed class FloorHeightAnimationEvent() : TypedEvent<ThornFloorHeightAnimationEvent>(ThornEventType.StartFloorHeightAnimation)
{
    private float _startHeight;

    private float _lastPercent;

    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        if (Find<CompoundEntity>(entities, EntityIndex, ThornEntityType.Deformable) is CompoundEntity entity)
        {
            if (entity.CompoundControl != null)
            {
                entity.CompoundControl.GetFloorHeight(ref _startHeight);
            }
            else
            {
                _startHeight = entity.FloorHeight = entity.CompoundData.FloorHeight;
            }
        }

        if (TargetEntityIndex != ThornEntity.InvalidIndex && Find<ScriptEntity>(entities, TargetEntityIndex) is ScriptEntity target)
        {
            EventData.FloorHeight = target.GetPosition().Y;
        }

        _lastPercent = 0.0f;
        SetEndTime();
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        float percent = GetPercent(now);
        float step = GetStep(percent, ref _lastPercent);

        if (Find<CompoundEntity>(entities, EntityIndex) is CompoundEntity entity)
        {
            if (entity.CompoundControl != null)
            {
                entity.CompoundControl.GetFloorHeight(ref _startHeight);
            }
            else
            {
                _startHeight = entity.FloorHeight;
            }

            if (TargetEntityIndex != ThornEntity.InvalidIndex && Find<ScriptEntity>(entities, TargetEntityIndex) is ScriptEntity target)
            {
                EventData.FloorHeight = target.GetPosition().Y;

                Transform part = Transform.Identity;
                if (GetPartTransform(target, EventData.TargetType, EventData.TargetPart, ref part))
                {
                    EventData.FloorHeight = part.Translation.Y;
                }
            }

            if (entity.CompoundControl != null)
            {
                float height = Interpolate(_startHeight, EventData.FloorHeight, step);
                entity.CompoundControl.SetFloorHeight(height);
                entity.FloorHeight = height;
            }
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornFloorHeightAnimationEvent floor)
    {
        EventData.FloorHeight = floor.FloorHeight;
        EventData.TargetPart = floor.TargetPart;
        EventData.TargetType = floor.TargetType;
    }

    protected override void ClearProperties()
    {
        EventData.TargetPart = null;
        EventData.TargetType = ThornTargetType.Root;
    }
}
