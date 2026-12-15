namespace Liberty.Game.Common.Ai;

public record struct DirectionWeights(float Left, float Right, float Up, float Down)
{
    public float this[PickedDirection direction]
    {
        set
        {
            switch (direction)
            {
                case PickedDirection.Left:
                    Left = value;
                    break;

                case PickedDirection.Right:
                    Right = value;
                    break;

                case PickedDirection.Up:
                    Up = value;
                    break;

                case PickedDirection.Down:
                    Down = value;
                    break;
            }
        }
    }
}
