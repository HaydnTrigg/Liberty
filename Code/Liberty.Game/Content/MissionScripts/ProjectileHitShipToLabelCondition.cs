using System.IO;
using Liberty.Game.Server.Space;
using static System.FormattableString;

namespace Liberty.Game.Content.MissionScripts;

public class ProjectileHitShipToLabelCondition : TriggerCondition
{
    public ProjectileHitShipToLabelCondition(MissionBase? mission) : base(mission)
    {
        RequiredHits = 1;
        SourceId = 0;
        HitCount = 0;
    }

    public IdString Label = new();

    public string Source { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public int RequiredHits;

    public uint SourceId;

    public int HitCount;

    public override void Read(IniFileReader ini)
    {
        Label.Id = NicknameId.Create(ini.GetValueString(0));
        RequiredHits = ini.GetValueInt(1);
        if (!ini.IsValueEmpty(2))
        {
            Source = ini.GetValueString(2);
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

    public override bool Test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        DamageMessage hit = (DamageMessage)data;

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

    public override void Save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"Cnd_ProjHitShipToLbl = {HitCount}"));
    }

    public override void Load(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_ProjHitShipToLbl"))
            {
                HitCount = ini.GetValueInt(0);
            }
        }
    }
}
