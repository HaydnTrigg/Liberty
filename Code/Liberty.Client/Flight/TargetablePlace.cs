namespace Liberty.Client.Flight;

public class TargetablePlace
{
    public TargetablePlace() => InSystem = true;

    public ObjectType Type;
    public Vector Position;
    public Vector WorldPosition;
    public ObjectId Id;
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
