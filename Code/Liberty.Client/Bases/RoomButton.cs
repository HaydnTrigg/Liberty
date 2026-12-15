namespace Liberty.Client.Bases;

public class RoomButton
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public virtual void Activate()
    {
    }

    public virtual void Update(float deltaTime)
    {
    }

    public RoomId Location;

    public HotspotBehavior Behavior = HotspotBehavior.None;

    public void Set(RoomId location, HotspotBehavior behavior)
    {
        this.Location = location;
        this.Behavior = behavior;
    }
}
