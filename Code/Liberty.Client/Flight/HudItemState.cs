namespace Liberty.Client.Flight;

public class HudItemState
{
    public HudItemState()
    {
        ToolTipIds = 0;
        Next = null;
    }

    protected virtual void Destruct()
    {
        Target.Delete();
    }

    public void Delete() => Destruct();

    public Watcher<SpaceObject> Target = new();

    public int ToolTipIds;

    public IHudItem? Next;
}
