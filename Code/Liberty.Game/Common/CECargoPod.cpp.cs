
namespace Liberty.Game.Common;

public partial class CECargoPod
{
    public CECargoPod(CEqObj? owner, ushort id, Archetype.CargoPod? archetype, bool temporary) : base(EquipType.CARGO_POD, owner, id, archetype, temporary)
    {
        cargo = null;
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
        return cargo != null && cargo.GetCount() > 0;
    }

    public override void Destroy()
    {
        base.Destroy();
    }

    public void FillPod(CECargo? contents)
    {
        cargo = contents;
        contents!.container = this;
    }

    public void EmptyPod()
    {
        if (cargo != null)
        {
            cargo.container = null;
            cargo = null;
        }
    }

    public CECargo? GetContents()
    {
        return cargo;
    }

    public new static CECargoPod? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == EquipType.CARGO_POD)
        {
            return (CECargoPod)equip;
        }
        return null;
    }
}

