
namespace Liberty.Game.Common;

public partial class BaseHint
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public BaseHint()
    {
    }

    public uint type;
}
