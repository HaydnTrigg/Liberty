namespace Liberty.Game.Content;

public class SpawnObstacle
{
    public SpawnObstacle()
    {
    }

    public SpawnObstacle(in Vector position, float radius)
    {
        this.Position = position;
        this.Radius = radius;
    }

    public Vector Position;
    public float Radius;

    public SpawnObstacle Clone()
    {
        SpawnObstacle copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(SpawnObstacle other)
    {
        Position = other.Position;
        Radius = other.Radius;
    }
}
