using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public sealed class ThornFloorHeightAnimationEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.StartFloorHeightAnimation, entity, target)
{
    public float FloorHeight;

    public string? TargetPart;

    public ThornTargetType TargetType;

    private float _startHeight;

    private float _lastPercent;

    internal override bool Start(uint now)
    {
        if (Entity is ThornCompoundEntity { EntityType: ThornEntityType.Deformable } entity)
        {
            if (entity.Control != null)
            {
                _startHeight = entity.Control.GetFloorHeight();
            }
            else
            {
                _startHeight = entity.CurrentFloorHeight = entity.FloorHeight;
            }
        }

        if (Target is ThornEntity target)
        {
            FloorHeight = target.GetPosition().Y;
        }

        _lastPercent = 0.0f;
        SetEndTime();
        return true;
    }

    internal override bool Update(uint now)
    {
        float percent = GetPercent(now);
        float step = GetStep(percent, ref _lastPercent);

        if (Entity is ThornCompoundEntity entity)
        {
            if (entity.Control != null)
            {
                _startHeight = entity.Control.GetFloorHeight();
            }
            else
            {
                _startHeight = entity.CurrentFloorHeight;
            }

            if (Target is ThornEntity target)
            {
                FloorHeight = target.GetPosition().Y;

                Transform part = Transform.Identity;
                if (GetPartTransform(target, TargetType, TargetPart, ref part))
                {
                    FloorHeight = part.Translation.Y;
                }
            }

            if (entity.Control != null)
            {
                float height = Interpolate(_startHeight, FloorHeight, step);
                entity.Control.SetFloorHeight(height);
                entity.CurrentFloorHeight = height;
            }
        }
        return IsRunning(now);
    }
}
