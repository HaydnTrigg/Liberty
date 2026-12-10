
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CECargoPod_cpp;

public partial class CECargoPod
{
    public CECargoPod(CEqObj? owner, ushort id, Archetype.CargoPod? archetype, bool temporary) : base(CARGO_POD_TYPE, owner, id, archetype, temporary)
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
        if (equip != null && equip.GetType() == CARGO_POD_TYPE)
        {
            return (CECargoPod)equip;
        }
        return null;
    }
}

internal static partial class CECargoPod_cpp
{
}
