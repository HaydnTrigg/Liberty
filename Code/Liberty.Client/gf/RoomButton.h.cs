
namespace Liberty.Client;

public partial class RoomButton
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public virtual void activate()
    {
    }

    public virtual void update(float dt)
    {
    }

    public uint location = 0;
    public int type = 0;
}

public partial class ExitDoorButton : RoomButton
{
    public int state = 0;
    public int launch = 0;
    public float time;
}

public partial class LaunchButton : ExitDoorButton
{
    public LaunchButton()
    {
        launch = 1;
    }
}

public partial class NewsVendorButton : RoomButton
{
}

public partial class MissionVendorButton : RoomButton
{
}
