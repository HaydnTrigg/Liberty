namespace Liberty.Game.Common.Ai;

public class DirectionPickerState
{
    public DirectionPickerState()
    {
        Weights[0] = 1.0f;
        Weights[1] = 1.0f;
        Weights[2] = 1.0f;
        Weights[3] = 1.0f;
        LastDirection = 0;
    }

    public int LastDirection;
    public float[] Weights = new float[4];
}
