using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class SetLifetimeAction : TriggerAction
{
    public string Ship { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public float Lifetime;

    public SetLifetimeAction(MissionBase mission) : base(mission)
    {
        Lifetime = 1.0f;
    }

    public override void Read(IniReader ini)
    {
        Ship = ini.GetString(0);
        Lifetime = ini.GetFloat(1);
    }

    public override void Execute()
    {
        NpcShip? npc = Mission.FindShip(Ship);
        if (npc != null)
        {
            npc.DespawnTime = Lifetime;
            npc.DespawnTimer = Lifetime;
            return;
        }

        uint label = NicknameId.Create(Ship);
        foreach (KeyValuePair<ObjectId, NpcShip> shipEntry in Mission.NpcShips)
        {
            if (shipEntry.Value.HasLabel(label))
            {
                shipEntry.Value.DespawnTime = Lifetime;
                shipEntry.Value.DespawnTimer = Lifetime;
            }
        }
    }
}
