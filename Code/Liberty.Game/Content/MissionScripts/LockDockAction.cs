using System;
using Liberty.Game.Content.Docking;
using Liberty.Game.Content.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class LockDockAction : TriggerAction
{
    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Gate { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public bool? Lock;

    public LockDockAction(MissionBase mission) : base(mission)
    {
        Object = "";
        Gate = "";
        Lock = null;
    }

    public override void Read(IniReader ini)
    {
        Object = ini.GetString(0);
        Gate = ini.GetString(1);

        if (string.Equals(ini.GetString(2), "lock", StringComparison.OrdinalIgnoreCase))
        {
            Lock = true;
        }
        else if (string.Equals(ini.GetString(2), "unlock", StringComparison.OrdinalIgnoreCase))
        {
            Lock = false;
        }
    }

    public override void Execute()
    {
        ObjectId id = ObjectId.FromNickname(Gate);
        ClientId client = Mission.OwnerClient;

        if (Object == PlayerShip.ScriptNickname)
        {
            if (Lock == true)
            {
                GateLocks.LockGate(client, id);
            }
            else if (Lock == false)
            {
                GateLocks.UnlockGate(client, id);
                GateLocks.UnlockGate(ClientId.All, id);
            }
        }
        else if (Object == "Everyone")
        {
            if (Lock == true)
            {
                GateLocks.LockGate(client, id);
                GateLocks.LockGateForNpcs(id);
            }
            else if (Lock == false)
            {
                GateLocks.UnlockGateForNpcs(id);
                GateLocks.UnlockGate(client, id);
                GateLocks.UnlockGate(ClientId.All, id);
            }
        }
    }
}
