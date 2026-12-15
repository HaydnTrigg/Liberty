using System;
using Liberty.Game.Server.Players;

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
        Ship = ArchetypeId.None;
    }

    public override void Read(IniFileReader ini)
    {
        if (!ini.IsValueEmpty(0))
        {
            if (!string.Equals(ini.GetValueString(0), "none", StringComparison.OrdinalIgnoreCase))
            {
                GameApi.GetShipId(ref Ship, ini.GetValueString(0));
            }
        }

        if (!ini.IsValueEmpty(1))
        {
            if (!string.Equals(ini.GetValueString(1), "none", StringComparison.OrdinalIgnoreCase))
            {
                uint id = 0;
                if (GameApi.GetLoadoutId(ref id, ini.GetValueString(1)))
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
