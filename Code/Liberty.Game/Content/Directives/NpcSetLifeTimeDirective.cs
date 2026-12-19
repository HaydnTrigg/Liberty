using Liberty.Game.Content.Systems;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.Directives;

public class NpcSetLifeTimeDirective : NpcDirective
{
    public override NpcDirectiveType GetDirectiveType()
    {
        return NpcDirectiveType.SetLifeTime;
    }

    public int LifeTime;

    public override bool Execute(NpcDirectives npc)
    {
        float time = (float)LifeTime;

        if (npc.IsNpcShip())
        {
            NpcShip ship = (NpcShip)npc;
            ship.DespawnTime = time;
            ship.DespawnTimer = time;
        }

        SystemInfo? system = npc.GetSystem();
        if (system != null)
        {
            foreach (NpcShip ship in system.Ships)
            {
                if (ship.GetId() != npc.GetId() && npc.Leader != -1 && ship.Leader == npc.Leader)
                {
                    ship.DespawnTime = time;
                    ship.DespawnTimer = time;
                }
            }
        }

        npc.NextDirective();
        return true;
    }

    public override void Read(IniReader ini)
    {
        LifeTime = ini.GetInt(0);
    }
}
