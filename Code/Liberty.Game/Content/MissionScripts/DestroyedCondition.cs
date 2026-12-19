using System;
using System.IO;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Space;
using static System.FormattableString;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class DestroyedCondition : TriggerCondition
{
    public DestroyedCondition(MissionBase mission) : base(mission)
    {
        RequiredCount = -1;
        Killer = "";
        KillerId = ObjectId.None;
        IgnoresLanding = true;
    }

    public int DestroyedCount;

    public int RequiredCount;

    public IdString Label = new();

    public string Killer { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public ObjectId KillerId;

    public DestroyType? Destruction;

    public bool IgnoresLanding;

    public override void Read(IniReader ini)
    {
        Label.Id = NicknameId.Create(ini.GetString(0));

        if (!ini.IsEmpty(1) && ini.GetInt(1) >= -1)
        {
            RequiredCount = ini.GetInt(1);
        }

        if (!ini.IsEmpty(2))
        {
            string how = ini.GetString(2);

            if (string.Equals(how, "EXPLODE", StringComparison.OrdinalIgnoreCase))
            {
                Destruction = DestroyType.Fuse;
            }
            else if (string.Equals(how, "SILENT", StringComparison.OrdinalIgnoreCase))
            {
                Destruction = DestroyType.Vanish;
            }
            else if (string.Equals(how, "ALL", StringComparison.OrdinalIgnoreCase))
            {
                IgnoresLanding = false;
            }
            else if (string.Equals(how, "ALL_IGNORE_LANDING", StringComparison.OrdinalIgnoreCase))
            {
                IgnoresLanding = true;
            }
        }

        if (!ini.IsEmpty(3))
        {
            Killer = ini.GetString(3);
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

    public override bool Test(ControllerMessage? message)
    {
        if (message is not ObjectDestroyedMessage destroyed || ContentPlayer.Find(Mission.OwnerClient) == null)
        {
            return false;
        }

        if (Destruction != null ? destroyed.Type != Destruction : IgnoresLanding && Mission.RequiredOwnerPlayer.Ship == null)
        {
            return false;
        }

        if (!Mission.HasLabel(destroyed.Object, Label.Id))
        {
            return false;
        }

        if (Killer.Length != 0 && !KillerId.IsValid)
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

    public override void Save(TextWriter file)
    {
        file.WriteLine(Invariant($"Cnd_Destroyed = {DestroyedCount}"));
    }

    public override void Load(IniReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("Cnd_Destroyed"))
            {
                DestroyedCount = ini.GetInt(0);
            }
        }
    }
}
