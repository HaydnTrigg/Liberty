using System;
using Liberty.Game.Server.Players;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SetShipAndLoadoutAction : TriggerAction
{
    public EquipmentItemVector Loadout = new();

    public ArchetypeId Ship;

    protected override void Destruct()
    {
        Loadout.Delete();
        base.Destruct();
    }

    public SetShipAndLoadoutAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        if (!ini.IsEmpty(0))
        {
            if (!string.Equals(ini.GetString(0), "none", StringComparison.OrdinalIgnoreCase))
            {
                GameApi.GetShipId(ref Ship, ini.GetString(0));
            }
        }

        if (!ini.IsEmpty(1))
        {
            if (!string.Equals(ini.GetString(1), "none", StringComparison.OrdinalIgnoreCase))
            {
                uint id = 0;
                if (GameApi.GetLoadoutId(ref id, ini.GetString(1)))
                {
                    GameApi.GetLoadout(Loadout, id);
                }
            }
        }
    }

    public override void Execute()
    {
        Player.SetShipAndLoadout(Mission.OwnerClient, Ship, Loadout);
    }
}
