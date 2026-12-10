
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
        return others.size() + equip.size();
    }

    public bool HasDecayingCargo()
    {
        return decayingCargo > 0;
    }

    public CEqObj? owner;
    public StdList<CEquip?> equip = new();
    public StdList<CEquip?> others = new();
    public int decayingCargo;
}
