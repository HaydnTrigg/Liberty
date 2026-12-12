using System.IO;
using static System.FormattableString;

namespace Liberty.Game.Content.MissionScripts;

public class LootAcquiredCondition : TriggerCondition
{
    public LootAcquiredCondition(MissionBase? mission) : base(mission)
    {
        RequiredCount = -1;
        LootLabel.Id = 0;
    }

    public IdString LootLabel = new();

    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public int AcquiredCount;

    public int RequiredCount;

    public override void Read(IniFileReader ini)
    {
        LootLabel.Id = NicknameId.Create(ini.GetValueString(0));
        Ship = ini.GetValueString(1);
        if (!ini.IsValueEmpty(2))
        {
            RequiredCount = ini.GetValueInt(2);
        }
    }

    public override void Activate()
    {
        AcquiredCount = 0;
    }

    public override bool Test(int @event, object? data)
    {
        if (data == null)
        {
            return false;
        }

        TractoredMessage acquired = (TractoredMessage)data;
        uint shipId = Mission.FindShipId(Ship);

        if (Mission.HasLabel(acquired.Loot, LootLabel.Id) && shipId == acquired.Ship)
        {
            AcquiredCount++;
        }

        return (shipId == acquired.Ship && RequiredCount == -1 && AcquiredCount == Mission.LabelObjects.Count(LootLabel.Id)) ||
            RequiredCount == AcquiredCount;
    }

    public override void Save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"Cnd_LootAcquired = {AcquiredCount}"));
    }

    public override void Load(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_LootAcquired"))
            {
                AcquiredCount = ini.GetValueInt(0);
            }
        }
    }
}
