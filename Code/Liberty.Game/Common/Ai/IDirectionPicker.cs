namespace Liberty.Game.Common.Ai;

public interface IDirectionPicker
{
    DirectionPickerState DirectionPickerState { get; }

    ref PickedDirection LastDirection => ref DirectionPickerState.LastDirection;

    ref DirectionWeights Weights => ref DirectionPickerState.Weights;

    PickedDirection PickDirection()
    {
        float leftWeight = LastDirection == PickedDirection.Left ? 0.0f : Weights.Left;
        float rightWeight = LastDirection == PickedDirection.Right ? 0.0f : Weights.Right;
        float upWeight = LastDirection == PickedDirection.Up ? 0.0f : Weights.Up;
        float downWeight = LastDirection == PickedDirection.Down ? 0.0f : Weights.Down;
        float draw = GameRandom.NextSingle() * (downWeight + upWeight + rightWeight + leftWeight);
        if (draw < leftWeight)
        {
            LastDirection = PickedDirection.Left;
        }
        else if (draw < rightWeight + leftWeight)
        {
            LastDirection = PickedDirection.Right;
        }
        else if (draw < upWeight + rightWeight + leftWeight)
        {
            LastDirection = PickedDirection.Up;
        }
        else
        {
            LastDirection = PickedDirection.Down;
        }
        return LastDirection;
    }
}
