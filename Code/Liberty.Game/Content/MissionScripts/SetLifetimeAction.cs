using System.Collections.Generic;

namespace Liberty.Game.Content.MissionScripts;

public class SetLifetimeAction : TriggerAction
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float Lifetime;

    public SetLifetimeAction(MissionBase mission) : base(mission)
    {
        Lifetime = 1.0f;
    }

    public override void Read(IniFileReader ini)
    {
        Ship = ini.GetValueString(0);
        Lifetime = ini.GetValueFloat(1);
    }

    public override void Execute()
    {
        NpcShip? npc = Mission.FindShip(Ship);
        if (npc != null)
        {
            npc.SetDespawnTime(Lifetime);
            npc.SetDespawnTimer(Lifetime);
            return;
        }

        uint label = NicknameId.Create(Ship);
        foreach (KeyValuePair<ObjectId, NpcShip> shipEntry in Mission.NpcShips)
        {
            if (shipEntry.Value.HasLabel(label))
            {
                shipEntry.Value.SetDespawnTime(Lifetime);
                shipEntry.Value.SetDespawnTimer(Lifetime);
            }
        }
    }
}
