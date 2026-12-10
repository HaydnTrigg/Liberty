
namespace Liberty.Game.Common;

public partial class EquipDescVector : IClone<EquipDescVector>
{
    public EquipDescVector()
    {
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public StdVector<EquipDesc> equip = new(() => new EquipDesc());

    public EquipDescVector Clone()
    {
        EquipDescVector copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EquipDescVector other)
    {
        equip.CopyFromDeep(other.equip);
    }
}
