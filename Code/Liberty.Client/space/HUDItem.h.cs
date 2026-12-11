
namespace Liberty.Client;

public partial interface HUDItem
{
    HUDItem_State HUDItem_state { get; }

    ref int toolTipIds => ref HUDItem_state.toolTipIds;

    ref HUDItem? next => ref HUDItem_state.next;

    void Delete();
}

public partial class HUDItem_State
{
    public HUDItem_State()
    {
        toolTipIds = 0;
        next = null;
    }

    protected virtual void Destruct()
    {
        target.Delete();
    }

    public void Delete() => Destruct();

    public Watcher<IObjRW> target = new();
    public int toolTipIds;
    public HUDItem? next;
}
