using System.Collections.Generic;

namespace Liberty.Game.Content.MissionScripts;

public class JumperAction : TriggerAction
{
    public IdString Label = new();

    public bool Jumper;

    public JumperAction(MissionBase mission) : base(mission)
    {
        Jumper = false;
    }

    public override void Read(IniFileReader ini)
    {
        Label.Id = NicknameId.Create(ini.GetValueString(0));
        Jumper = ini.GetValueBool(1);
    }

    public override void Execute()
    {
        foreach (KeyValuePair<ObjectId, NpcShip> shipEntry in Mission.NpcShips)
        {
            NpcShip npc = shipEntry.Value;
            if (!npc.HasLabel(Label.Id))
            {
                continue;
            }

            MissionShip? ship = Mission.FindMissionShip(npc.Nickname);
            if (ship == null)
            {
                continue;
            }

            ship.Jumper = Jumper;
            if (Jumper)
            {
                if (Mission.FindOwnedShip(npc.Nickname) == null)
                {
                    Mission.Jumpers.Add(new MissionOwnedObject(npc));
                }
            }
            else
            {
                Mission.RemoveOwnedShip(npc.GetId());
            }
        }
    }
}
