
namespace Liberty.Game.Content;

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
    public uint random_seed;
    public VignetteTreePath tree_path = new();
    public StdList<RefPtr<EncounterDesc>> encounters = new(() => new RefPtr<EncounterDesc>());
}

public partial class DestroyMissionCreator : IMissionCreator
{
    public override void destroy_parms(Pub.Controller.CreateParms? parms)
    {
    }

    private RefPtr<DestroyMissionInfo> info = new();

    protected override void Destruct()
    {
        info.Delete();
        base.Destruct();
    }
}
