using System;
using System.IO;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;
using static System.FormattableString;

namespace Liberty.Game.Content.MissionScripts;

public class DestroyedCondition : TriggerCondition
{
    private const int AnyDestruction = 999;

    private const int AnyDestructionIgnoringLanding = 998;

    public DestroyedCondition(MissionBase? mission) : base(mission)
    {
        RequiredCount = -1;
        Killer = "";
        KillerId = 0;
        DestructionKind = AnyDestructionIgnoringLanding;
    }

    public int DestroyedCount;

    public int RequiredCount;

    public IdString Label = new();

    public string Killer { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public uint KillerId;

    public int DestructionKind;

    public override void Read(IniFileReader ini)
    {
        Label.Id = NicknameId.Create(ini.GetValueString(0));

        if (!ini.IsValueEmpty(1) && ini.GetValueInt(1) >= -1)
        {
            RequiredCount = ini.GetValueInt(1);
        }

        if (!ini.IsValueEmpty(2))
        {
            string? how = ini.GetValueString(2);

            if (string.Equals(how, "EXPLODE", StringComparison.OrdinalIgnoreCase))
            {
                DestructionKind = (int)DestroyType.Fuse;
            }
            else if (string.Equals(how, "SILENT", StringComparison.OrdinalIgnoreCase))
            {
                DestructionKind = (int)DestroyType.Vanish;
            }
            else if (string.Equals(how, "ALL", StringComparison.OrdinalIgnoreCase))
            {
                DestructionKind = AnyDestruction;
            }
            else if (string.Equals(how, "ALL_IGNORE_LANDING", StringComparison.OrdinalIgnoreCase))
            {
                DestructionKind = AnyDestructionIgnoringLanding;
            }
        }

        if (!ini.IsValueEmpty(3))
        {
            Killer = ini.GetValueString(3);
        }
    }

    public override void Activate()
    {
        DestroyedCount = 0;
        if (Killer.Length != 0)
        {
            KillerId = Mission.FindShipId(Killer);
        }
    }

    public override bool Test(int @event, object? data)
    {
        ObjectDestroyedMessage? destroyed = (ObjectDestroyedMessage?)data;

        if (data == null || ContentPlayer.Find(Mission.OwnerClient) == null)
        {
            return false;
        }

        if (!((int)destroyed.Type == DestructionKind || DestructionKind == AnyDestruction ||
            (Mission.OwnerPlayer.Ship != null && DestructionKind == AnyDestructionIgnoringLanding)))
        {
            return false;
        }

        if (!Mission.HasLabel(destroyed.Object, Label.Id))
        {
            return false;
        }

        if (Killer.Length != 0 && NicknameId.IsNull(KillerId))
        {
            KillerId = Mission.FindShipId(Killer);
        }

        if (!TriggerCondition.Matches(destroyed.Killer, KillerId))
        {
            return false;
        }

        if (RequiredCount == -1)
        {
            return Mission.LabelObjects.Count(Label.Id) <= 1;
        }
        return ++DestroyedCount == RequiredCount;
    }

    public override void Save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"Cnd_Destroyed = {DestroyedCount}"));
    }

    public override void Load(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_Destroyed"))
            {
                DestroyedCount = ini.GetValueInt(0);
            }
        }
    }
}
