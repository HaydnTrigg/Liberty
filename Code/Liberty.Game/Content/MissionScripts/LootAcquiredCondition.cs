using System.IO;
using static System.FormattableString;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class LootAcquiredCondition : TriggerCondition
{
    public LootAcquiredCondition(MissionBase mission) : base(mission)
    {
        RequiredCount = -1;
        LootLabel.Id = 0;
    }

    public IdString LootLabel = new();

    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public int AcquiredCount;

    public int RequiredCount;

    public override void Read(IniReader ini)
    {
        LootLabel.Id = NicknameId.Create(ini.GetString(0));
        Ship = ini.GetString(1);
        if (!ini.IsEmpty(2))
        {
            RequiredCount = ini.GetInt(2);
        }
    }

    public override void Activate()
    {
        AcquiredCount = 0;
    }

    public override bool Test(ControllerMessage? message)
    {
        if (message is not TractoredMessage acquired)
        {
            return false;
        }

        ObjectId shipId = Mission.FindShipId(Ship);

        if (Mission.HasLabel(acquired.Loot, LootLabel.Id) && shipId == acquired.Ship)
        {
            AcquiredCount++;
        }

        return (shipId == acquired.Ship && RequiredCount == -1 && AcquiredCount == Mission.LabelObjects.Count(LootLabel.Id)) ||
            RequiredCount == AcquiredCount;
    }

    public override void Save(TextWriter file)
    {
        file.WriteLine(Invariant($"Cnd_LootAcquired = {AcquiredCount}"));
    }

    public override void Load(IniReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_LootAcquired"))
            {
                AcquiredCount = ini.GetInt(0);
            }
        }
    }
}
