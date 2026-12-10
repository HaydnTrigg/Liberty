
namespace Liberty.Client;

public partial class DeformMotion
{
    public int inst;
    public uint id;
    public int event_id;
    public bool active;
}

public partial class DeformAim
{
    public global::Liberty.Rendering.Characters.ScriptLink? handle;
    public uint ik_id;
    public Csys target = new();
    public bool active;
    public bool started;
}

public partial class Thorn_Deformable : Thorn_Component
{
    public int alloc_aim(uint ik_id, Vector pos, Matrix3 orient)
    {
        int slot = -1;
        for (int i = 0; i < MAX_DEFORM_AIMS; i++)
        {
            if (!aims[i].active)
            {
                slot = i;
                break;
            }
        }
        if (slot != -1)
        {
            aims[slot].ik_id = ik_id;
            aims[slot].target.pos = pos;
            aims[slot].active = true;
            aims[slot].target.orient = orient;
        }
        return slot;
    }

    public override int get_instance()
    {
        return character.get_instance();
    }

    public CharacterObject? character;
    public string? name;
    public float floor_height;
    public DeformMotion[] motions = Arrays.New<DeformMotion>(32);
    public DeformAim[] aims = Arrays.New<DeformAim>(32);
}

public static partial class Globals
{
    public const int MAX_DEFORM_MOTIONS = 32;
    public const int MAX_DEFORM_AIMS = 32;
}
