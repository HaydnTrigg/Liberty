
namespace Liberty.Game.Common;

public partial class CEAttachedFX : CExternalEquip
{
    public CEAttachedFX(CEqObj? owner, ushort id, Archetype.AttachedFXEquip? archetype, bool temporary) : base(EquipType.ATTACHED_FX, owner, id, archetype, temporary)
    {
    }
}
