using System.IO;
using Liberty.Game.Server.Space;
using static System.FormattableString;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class ProjectileHitShipToLabelCondition : TriggerCondition
{
    public ProjectileHitShipToLabelCondition(MissionBase mission) : base(mission)
    {
        RequiredHits = 1;
    }

    public IdString Label = new();

    public string Source { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public int RequiredHits;

    public ObjectId SourceId;

    public int HitCount;

    public override void Read(IniReader ini)
    {
        Label.Id = NicknameId.Create(ini.GetString(0));
        RequiredHits = ini.GetInt(1);
        if (!ini.IsEmpty(2))
        {
            Source = ini.GetString(2);
        }
    }

    public override void Activate()
    {
        if (Source.Length != 0)
        {
            SourceId = Mission.FindObjectId(Source);
        }
        HitCount = 0;
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is not DamageMessage hit)
        {
            return false;
        }

        if (Source.Length != 0)
        {
            SourceId = Mission.FindObjectId(Source);
        }

        if (!Mission.HasLabel(hit.Object, Label.Id))
        {
            return false;
        }

        return TriggerCondition.Matches(hit.Inflictor, SourceId) && ++HitCount >= RequiredHits;
    }

    public override void Save(TextWriter file)
    {
        file.WriteLine(Invariant($"Cnd_ProjHitShipToLbl = {HitCount}"));
    }

    public override void Load(IniReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_ProjHitShipToLbl"))
            {
                HitCount = ini.GetInt(0);
            }
        }
    }
}
