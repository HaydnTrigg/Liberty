
namespace Liberty.Game.Common;

public partial interface CBase
{
    CBase_State CBase_state { get; }

    ref CObject? cobj => ref CBase_state.cobj;

    void cobject(CObject? @object)
    {
        cobj = @object;
    }

    CObject? cobject()
    {
        return cobj;
    }
}

public partial class CBase_State
{
    public CBase_State()
    {
        cobj = null;
    }

    public CObject? cobj;
}
