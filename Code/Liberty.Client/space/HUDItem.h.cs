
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

    public string name { get; set => field = Text.Fit(value, 31); } = "";
    public Watcher<IObjRW> target = new();
    public int toolTipIds;
    public HUDItem? next;
}

public partial class HUDItem_Factory
{
    public HUDItem_Factory(string? name)
    {
        next = null;
        this.name = name ?? "";
        HUD_AddFactory(this);
    }

    protected virtual void Destruct()
    {
        HUD_RemoveFactory(this);
    }

    public void Delete() => Destruct();

    public HUDItem_Factory? next;
    public string name { get; set => field = Text.Fit(value, 31); } = "";
}

public partial class HUDFACTORY<T> : HUDItem_Factory where T : HUDItem
{
    public HUDFACTORY(string? name, global::System.Func<INI_Reader, T> construct) : base(name)
    {
        this.construct = construct;
    }

    public override HUDItem? create(INI_Reader ini)
    {
        return construct(ini);
    }

    private readonly global::System.Func<INI_Reader, T> construct;
}
