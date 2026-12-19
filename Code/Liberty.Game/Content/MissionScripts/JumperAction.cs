using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class JumperAction : TriggerAction
{
    public IdString Label = new();

    public bool Jumper;

    public JumperAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Label.Id = NicknameId.Create(ini.GetString(0));
        Jumper = ini.GetBool(1);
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
