
namespace Liberty.Game.Common;

public partial class CAttachedEquip : CExternalEquip
{
    protected CAttachmentObj? attachment;
    protected CObject? debris_object;
    protected float hit_points;
    protected DamageEntry.SubObjFate fate;
    protected bool sphere_cached;
    protected float sphere_radius;
    protected Vector sphere_centre;
}
