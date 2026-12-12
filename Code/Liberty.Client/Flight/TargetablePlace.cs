namespace Liberty.Client.Flight;

public class TargetablePlace
{
    public TargetablePlace()
    {
        Type = 0;
        Position = new Vector(0.0f, 0.0f, 0.0f);
        WorldPosition = new Vector(0.0f, 0.0f, 0.0f);
        Id = 0;
        Radius = 0.0f;
        UnderMouse = false;
        Distance = 0.0f;
        Listed = false;
        OnScreen = false;
        PlayerShip = false;
        InSystem = true;
        Objective = false;
        Waypoint = false;
    }

    public ObjectType Type;
    public Vector Position;
    public Vector WorldPosition;
    public uint Id;
    public float Radius;
    public bool UnderMouse;
    public float Distance;
    public bool Listed;
    public bool OnScreen;
    public bool PlayerShip;
    public bool InSystem;
    public bool Objective;
    public bool Waypoint;
}
