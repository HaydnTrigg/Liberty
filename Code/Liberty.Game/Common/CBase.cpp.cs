
namespace Liberty.Game.Common;

public partial class CBase_State
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();
}

