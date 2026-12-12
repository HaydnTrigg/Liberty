using System.Collections.Generic;

namespace Liberty.Game.Common;

public class EquipTraverser
{
    public void Restart()
    {
        State = 0;
    }

    public EquipType TypeMask;
    public bool IncludeDestroyed;
    public int State;
    public LinkedListNode<Equip?>? Current;

    public EquipTraverser()
    {
        TypeMask = EquipType.All;
        IncludeDestroyed = false;
        State = 0;
    }

    public EquipTraverser(EquipType types)
    {
        TypeMask = types;
        IncludeDestroyed = false;
        State = 0;
    }

    public EquipTraverser(EquipType types, bool includeDestroyed)
    {
        TypeMask = types;
        IncludeDestroyed = includeDestroyed;
        State = 0;
    }
}
