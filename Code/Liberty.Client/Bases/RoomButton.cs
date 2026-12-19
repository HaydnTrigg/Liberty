namespace Liberty.Client.Bases;

public class RoomButton
{
    public virtual void Delete()
    {
    }

    public virtual void Activate()
    {
    }

    public virtual void Update(float deltaTime)
    {
    }

    public RoomId Location;

    public HotspotBehavior Behavior;

    public void Set(RoomId location, HotspotBehavior behavior)
    {
        this.Location = location;
        this.Behavior = behavior;
    }
}
