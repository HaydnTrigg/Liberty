namespace Liberty.Game.Common.Ai;

public interface IDirectionPicker
{
    DirectionPickerState DirectionPickerState { get; }

    ref int LastDirection => ref DirectionPickerState.LastDirection;

    ref float[] Weights => ref DirectionPickerState.Weights;

    void SetWeights(float leftWeight, float rightWeight, float upWeight, float downWeight)
    {
        Weights[0] = leftWeight;
        Weights[1] = rightWeight;
        Weights[2] = upWeight;
        Weights[3] = downWeight;
    }

    int PickDirection()
    {
        float leftWeight = LastDirection == 1 ? 0.0f : Weights[0];
        float rightWeight = LastDirection == 2 ? 0.0f : Weights[1];
        float upWeight = LastDirection == 3 ? 0.0f : Weights[2];
        float downWeight = LastDirection == 4 ? 0.0f : Weights[3];
        float draw = GameRandom.NextSingle() * (downWeight + upWeight + rightWeight + leftWeight);
        if (draw < leftWeight)
        {
            LastDirection = 1;
        }
        else if (draw < rightWeight + leftWeight)
        {
            LastDirection = 2;
        }
        else if (draw < upWeight + rightWeight + leftWeight)
        {
            LastDirection = 3;
        }
        else
        {
            LastDirection = 4;
        }
        return LastDirection;
    }
}
