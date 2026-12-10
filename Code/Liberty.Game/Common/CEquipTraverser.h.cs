
namespace Liberty.Game.Common;

public partial class CEquipTraverser
{
    public void Restart()
    {
        state = 0;
    }

    public int typeMask;
    public bool includeDestroyed;
    public int state;
    public StdList<CEquip?>.Iterator current = new();
}
