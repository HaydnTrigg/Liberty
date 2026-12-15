using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public class EquipTraverser
{
    public void Restart()
    {
        State = EquipTraverserState.Start;
    }

    public EquipType TypeMask;
    public bool IncludeDestroyed;
    public EquipTraverserState State;
    public LinkedListNode<Equip?>? Current;

    public LinkedListNode<Equip?> RequiredCurrent => Current ?? throw new InvalidOperationException("The walk is in no list.");

    public EquipTraverser()
    {
        TypeMask = EquipType.All;
        IncludeDestroyed = false;
        State = EquipTraverserState.Start;
    }

    public EquipTraverser(EquipType types)
    {
        TypeMask = types;
        IncludeDestroyed = false;
        State = EquipTraverserState.Start;
    }

    public EquipTraverser(EquipType types, bool includeDestroyed)
    {
        TypeMask = types;
        IncludeDestroyed = includeDestroyed;
        State = EquipTraverserState.Start;
    }
}
