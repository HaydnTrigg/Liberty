
namespace Liberty.Game.Common;

public partial class EquipDescList : IClone<EquipDescList>
{
    public EquipDescList()
    {
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public StdList<EquipDesc> equip = new(() => new EquipDesc());

    public EquipDescList Clone()
    {
        EquipDescList copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EquipDescList other)
    {
        equip.CopyFromDeep(other.equip);
    }
}
