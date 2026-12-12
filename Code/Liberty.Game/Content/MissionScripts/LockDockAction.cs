using System;
using Liberty.Game.Content.Docking;
using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.MissionScripts;

public class LockDockAction : TriggerAction
{
    public string Object { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public string Gate { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public bool? Lock;

    public LockDockAction(MissionBase? mission) : base(mission)
    {
        Object = "";
        Gate = "";
        Lock = null;
    }

    public override void Read(IniFileReader ini)
    {
        Object = ini.GetValueString(0);
        Gate = ini.GetValueString(1);

        if (string.Equals(ini.GetValueString(2), "lock", StringComparison.OrdinalIgnoreCase))
        {
            Lock = true;
        }
        else if (string.Equals(ini.GetValueString(2), "unlock", StringComparison.OrdinalIgnoreCase))
        {
            Lock = false;
        }
    }

    public override void Execute()
    {
        uint id = GameApi.GetNicknameId(Gate);
        uint client = Mission.OwnerClient;

        if (Object == PlayerShip.ScriptNickname)
        {
            if (Lock == true)
            {
                GateLocks.LockGate(client, id);
            }
            else if (Lock == false)
            {
                GateLocks.UnlockGate(client, id);
                GateLocks.UnlockGate(ObjectIds.All, id);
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
                GateLocks.UnlockGate(ObjectIds.All, id);
            }
        }
    }
}
