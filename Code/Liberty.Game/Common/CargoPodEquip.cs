namespace Liberty.Game.Common;

public class CargoPodEquip : AttachedEquip
{
    public CargoEquip? Cargo;

    public CargoPodEquip(EquippedObject? owner, ushort id, Archetype.CargoPod? archetype, bool temporary) : base(EquipType.CargoPod, owner, id, archetype, temporary)
    {
        Cargo = null;
        base.Activate(true);
    }

    protected override void Destruct()
    {
        EmptyPod();
        base.Destroy();
        base.Destruct();
    }

    public override bool IsLootable()
    {
        return Cargo != null && Cargo.GetCount() > 0;
    }

    public override void Destroy()
    {
        base.Destroy();
    }

    public void FillPod(CargoEquip? contents)
    {
        Cargo = contents;
        contents!.Container = this;
    }

    public void EmptyPod()
    {
        if (Cargo != null)
        {
            Cargo.Container = null;
            Cargo = null;
        }
    }

    public CargoEquip? GetContents()
    {
        return Cargo;
    }

    public new static CargoPodEquip? Cast(Equip? equip)
    {
        if (equip != null && equip.GetType() == EquipType.CargoPod)
        {
            return (CargoPodEquip)equip;
        }
        return null;
    }
}
