using System.IO;
using Liberty.Game.Server.Space;
using static System.FormattableString;

namespace Liberty.Game.Content.MissionScripts;

public class ProjectileHitCondition : TriggerCondition
{
    public ProjectileHitCondition(MissionBase mission) : base(mission)
    {
        Target = "";
        Source = "";
        RequiredHits = 1;
        TargetId = ObjectId.None;
        SourceId = ObjectId.None;
        HitCount = 0;
    }

    public string Target { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Source { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public int RequiredHits;

    public ObjectId TargetId;

    public ObjectId SourceId;

    public int HitCount;

    public override void Read(IniFileReader ini)
    {
        Target = ini.GetValueString(0);
        RequiredHits = ini.GetValueInt(1);
        if (!ini.IsValueEmpty(2))
        {
            Source = ini.GetValueString(2);
        }
    }

    public override void Activate()
    {
        TargetId = Mission.FindObjectId(Target);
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

        if (!TargetId.IsValid)
        {
            TargetId = Mission.FindObjectId(Target);
        }
        if (Source.Length != 0 && !SourceId.IsValid)
        {
            SourceId = Mission.FindObjectId(Source);
        }

        return TargetId.IsValid && hit.Object == TargetId && TriggerCondition.Matches(hit.Inflictor, SourceId) && ++HitCount >= RequiredHits;
    }

    public override void Save(TextWriter file)
    {
        file.WriteLine(Invariant($"Cnd_ProjHit = {HitCount}"));
    }

    public override void Load(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_ProjHit"))
            {
                HitCount = ini.GetValueInt(0);
            }
        }
    }
}
