
namespace Liberty.Game.Common;

public abstract partial class IObjInspectImpl : IObjRW, CBase
{
    protected virtual void Destruct()
    {
        CBase_state.Delete();
        Watchable.Destruct(this);
    }

    public void Delete() => Destruct();

    public CBase_State CBase_state { get; } = new();
}
