
namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class DestroyMissionInfo : RandomMissionInfo
{
    public DestroyMissionInfo()
    {
        objective_position = new Vector(0.0f, 0.0f, 0.0f);
        objective_zone = 0;
        random_seed = 0;
    }

    public Vector objective_position;
    public uint objective_zone;
    public int random_seed;
    public VignetteTreePath tree_path = new();
    public List<RefPtr<EncounterDesc>> encounters = new();
}

public partial class DestroyMissionCreator : IMissionCreator
{
    public override void destroy_parms()
    {
    }

    private RefPtr<DestroyMissionInfo> info = new();

    protected override void Destruct()
    {
        info.release();
        base.Destruct();
    }
}
