using Liberty.Game.Content.Systems;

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
            ship.SetDespawnTime(time);
            ship.SetDespawnTimer(time);
        }

        SystemInfo? system = npc.GetSystem();
        if (system != null)
        {
            foreach (NpcShip ship in system.Ships)
            {
                if (ship.GetId() != npc.GetId() && npc.Leader != -1 && ship.Leader == npc.Leader)
                {
                    ship.SetDespawnTime(time);
                    ship.SetDespawnTimer(time);
                }
            }
        }

        npc.NextDirective();
        return true;
    }

    public override void Read(IniFileReader ini)
    {
        LifeTime = ini.GetValueInt(0);
    }
}
