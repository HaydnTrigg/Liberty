
namespace Liberty.Game.Common;

public partial class EquipDesc : IClone<EquipDesc>
{
    public uint get_arch_id()
    {
        return archID;
    }

    public int get_count()
    {
        return count;
    }

    public ref readonly CacheString get_hardpoint()
    {
        return ref hardpoint;
    }

    public ushort get_id()
    {
        return id;
    }

    public int get_owner()
    {
        return owner;
    }

    public float get_status()
    {
        return status;
    }

    public bool get_temporary()
    {
        return temporary;
    }

    public bool is_equipped()
    {
        return equipped;
    }

    public void set_temporary(bool isTemporary)
    {
        temporary = isTemporary;
    }

    public bool Equal(EquipDesc other)
    {
        return id == other.id;
    }

    public bool NotEqual(EquipDesc other)
    {
        return id != other.id;
    }

    public bool CompareTo(EquipDesc other)
    {
        return id < other.id;
    }

    public bool Greater(EquipDesc other)
    {
        return id > other.id;
    }

    public static readonly CacheString CARGO_BAY_HP_NAME = new("BAY");
    public bool selected;
    public ushort id;
    public uint archID;
    public CacheString hardpoint = new();
    public bool equipped;
    public float status;
    public int count;
    public bool temporary;
    public int owner;

    public EquipDesc Clone()
    {
        EquipDesc copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(EquipDesc other)
    {
        selected = other.selected;
        id = other.id;
        archID = other.archID;
        hardpoint = other.hardpoint;
        equipped = other.equipped;
        status = other.status;
        count = other.count;
        temporary = other.temporary;
        owner = other.owner;
    }
}
