global using static Liberty.Client.CharacterObject_h;

namespace Liberty.Client;

public partial class DeformableModel : IClone<DeformableModel>
{
    public global::Liberty.Rendering.Characters.DeformableObject? deformable;
    public int[] lods = new int[4];
    public float[][] distances = Arrays.Jagged<float>(4, 16);
    public DetailSwitchTable?[] tables = new DetailSwitchTable?[4];

    public DeformableModel Clone()
    {
        var copy = new DeformableModel();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(DeformableModel other)
    {
        deformable = other.deformable;
        global::System.Array.Copy(other.lods, lods, lods.Length);
        for (int i = 0; i < distances.Length; i++)
        {
            global::System.Array.Copy(other.distances[i], distances[i], distances[i].Length);
        }
        global::System.Array.Copy(other.tables, tables, tables.Length);
    }
}

public partial class CharacterDesc
{
    public CharacterProperties properties = new();
    public CharPlaceInfo? place;
    public int index;
    public bool unplaced;
    public Csys csys = new();
}

public partial class CharacterPart
{
    public CharacterPart()
    {
        instance = -1;
        name = null;
        used = false;
    }

    protected virtual void Destruct()
    {
        instance = -1;
        used = false;
    }

    public void Delete() => Destruct();

    public string? name;
    public int instance;
    public bool used;
}

public partial class CharacterHotspot : Hotspot
{
    public CharacterHotspot()
    {
        target = null;
        offscreen = false;
    }

    public void set_owner(SupportObject? @object, int hotspot_id)
    {
        enabled = true;
        owner = @object;
        id = hotspot_id;
    }
}

public partial class CharacterObject : SupportObject
{
    public global::Liberty.Rendering.Characters.DeformableObject? get_deformable()
    {
        return model.deformable;
    }

    public DeformableModel model = new();
    public CharacterProperties properties = new();
    public CharPlaceInfo? place;
    public int place_index;
    public int[] mesh_index = new int[4];
    public int[] accessories = new int[8];
    public HardpointSummary[] accessory_hardpoints = Arrays.New<HardpointSummary>(8);
    public int accessory_count;
    public CharacterHotspot? hotspot;
    public bool hover;
    public string? name;
    public int type;
    public HardpointSummary hardpoints = new();
    public CharacterPart[] parts = Arrays.New<CharacterPart>(5);
    public ScriptSequence? sequence;
    public string? script_name;
    public bool started;
    public int scripted_state;
    public int motions;
    public int aims;
    public bool dirty;
    public Vector last_position;
    public Matrix3 last_orientation;
    public bool has_last;
    public bool low_detail;
}

public static partial class Globals
{
    public const int CHARACTER_PARTS = 4;
    public const int CHARACTER_PART_LODS = 16;
    public const int CHARACTER_ACCESSORIES = 8;
}

public static partial class CharacterObject_h
{
    public const int VENDOR_NONE = 0;
    public const int VENDOR_BARTENDER = 1;
    public const int VENDOR_TRADER = 2;
    public const int VENDOR_SHIP_DEALER = 3;
    public const int VENDOR_EQUIPMENT_DEALER = 4;
}
