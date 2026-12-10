
namespace Liberty.Client;

public partial class Thorn_Compound : Thorn_Component
{
    public int add_motion(int event_id)
    {
        for (int i = 0; i < MAX_COMPOUND_MOTIONS; i++)
        {
            if (!motion_used[i])
            {
                motion_event[i] = event_id;
                motion_used[i] = true;
                return i;
            }
        }
        return -1;
    }

    public global::Liberty.Files.FileSystems.GenResult get_root_transform(ref Transform transform)
    {
        if (instance == -1)
        {
            return global::Liberty.Files.FileSystems.GenResult.Generic;
        }
        Vector pos = DALib.Engine.GetPosition(instance);
        Matrix3 orient = DALib.Engine.GetOrientation(instance);
        transform.Translation = pos;
        transform.Orientation = orient;
        return global::Liberty.Files.FileSystems.GenResult.Ok;
    }

    public void remove_motion(int slot)
    {
        DALib.Anim.ScriptStop(motion[slot]);
        DALib.Anim.ReleaseScriptInstance(motion[slot]);
        motion[slot] = -1;
        motion_event[slot] = -1;
        motion_used[slot] = false;
    }

    public override int get_instance()
    {
        return instance;
    }

    public SupportObject? @object;
    public int instance;
    public Liberty.Engine.Scene.Animation.ScriptSet? scripts;
    public int category;
    public bool owned;
    public Csys origin = new();
    public Csys frame = new();
    public int[] motion = new int[16];
    public int[] motion_event = new int[16];
    public bool[] motion_used = new bool[16];
    public HardpointSummary hardpoints = new();

    protected override void Destruct()
    {
        hardpoints.Delete();
        base.Destruct();
    }
}

public static partial class Globals
{
    public const int MAX_COMPOUND_MOTIONS = 16;
}
