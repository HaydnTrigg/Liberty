using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class CEquipManager
{
    public CEquipManager()
    {
        owner = null;
        decayingCargo = 0;
    }

    public int Size()
    {
        return others.Count + equip.Count;
    }

    public bool HasDecayingCargo()
    {
        return decayingCargo > 0;
    }

    public CEqObj? owner;
    public LinkedList<CEquip?> equip = [];
    public LinkedList<CEquip?> others = [];
    public int decayingCargo;
}
