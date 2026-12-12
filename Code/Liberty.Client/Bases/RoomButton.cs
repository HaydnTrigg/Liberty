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

    public uint Location = 0;

    public int Type = 0;

    public void Set(uint location, int type)
    {
        this.Location = location;
        this.Type = type;
    }
}
