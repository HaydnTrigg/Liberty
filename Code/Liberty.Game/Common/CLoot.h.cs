
namespace Liberty.Game.Common;

public partial class CLoot : CSimple
{
    public new partial class CreateParms : CSimple.CreateParms
    {
        public uint owner;
        public uint idsName;
        public Archetype.Equipment? contents;
        public uint units;
        public float contentsHitPts;
        public bool canAITractor;
        public bool temporary;
    }

    public uint get_owner()
    {
        return owner;
    }

    public Archetype.Equipment? container_arch()
    {
        return (Archetype.Equipment?)get_archetype();
    }

    public Archetype.Equipment? contents_arch()
    {
        return contentsArch;
    }

    public uint get_units()
    {
        return units;
    }

    public void set_units(uint count)
    {
        units = count;
    }

    public float get_contents_hit_pts()
    {
        return contentsHitPts;
    }

    public void set_contents_hit_pts(float hit_pts)
    {
        contentsHitPts = hit_pts;
    }

    public float get_volume()
    {
        return units * contentsArch.volume;
    }

    public bool can_ai_tractor()
    {
        return canAiTractor;
    }

    public bool is_loot_temporary()
    {
        return temporary;
    }

    public new static CLoot? cast(CObject? @object)
    {
        return @object != null && (@object.objectClass & CObject.Class.CLOOT_OBJECT) == CObject.Class.CLOOT_OBJECT ? (CLoot)@object : null;
    }

    public new static CLoot? cast(CBase? @base)
    {
        return @base != null ? cast(@base.cobj) : null;
    }

    public uint owner;
    public uint idsName;
    public Archetype.Equipment? contentsArch;
    public uint units;
    public float contentsHitPts;
    public float ownerSafeTime;
    public bool canAiTractor;
    public bool temporary;
    public uint unknown100;
}
