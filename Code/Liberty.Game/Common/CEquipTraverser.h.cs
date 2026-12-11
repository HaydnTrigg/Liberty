using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class CEquipTraverser
{
    public void Restart()
    {
        state = 0;
    }

    public EquipType typeMask;
    public bool includeDestroyed;
    public int state;
    public LinkedListNode<CEquip?>? current;
}
