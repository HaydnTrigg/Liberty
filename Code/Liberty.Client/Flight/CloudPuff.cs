namespace Liberty.Client.Flight;

public class CloudPuff
{
    public CloudPuff()
    {
        Placed = false;
        Hidden = false;
    }

    public Vector Position;
    public Vector Color;
    public float Size;
    public int Shape;
    public Vector FlashPosition;
    public Vector FlashUp;
    public float FlashTime;
    public float FlashBrightness;
    public Vector Drift;
    public bool Placed;
    public bool Hidden;
    public float Depth;

    public void Init(in Vector position, float radius, in Vector colorA, in Vector colorB, global::System.ReadOnlySpan<float> weights, int shapeCount)
    {
        this.Position = position;
        Size = SpaceRandom.Range(0.8f, 1.2f) * radius;
        Color = colorA + (colorB - colorA) * GameRandom.NextSingle();
        Shape = GameRandom.Next(shapeCount);
        float pick = (float)SpaceRandom.NextFraction();
        float sum = 0.0f;
        for (int shapeIndex = 0; shapeIndex < shapeCount; shapeIndex++)
        {
            sum += weights[shapeIndex];
            if (pick < sum)
            {
                Shape = shapeIndex;
                break;
            }
        }
        Depth = 0;
        FlashTime = -1.0f;
    }
}
