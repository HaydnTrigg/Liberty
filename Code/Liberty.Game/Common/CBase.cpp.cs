
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CBase_cpp;

public partial class CBase_State
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();
}

public partial interface CBase
{
    int get_index()
    {
        return cobj.get_index();
    }
}

internal static partial class CBase_cpp
{
}
