namespace Liberty.Game.Common.Ai;

public class DirectionPickerState
{
    public PickedDirection LastDirection;
    public DirectionWeights Weights = new(1.0f, 1.0f, 1.0f, 1.0f);
}
