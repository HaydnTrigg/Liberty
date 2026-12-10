
namespace Liberty.Game.Content;
using static Liberty.Game.Content.PlayerShip_cpp;

public partial class PlayerShip
{
    public PlayerShip(PlayerShipInfo? info) : base(info)
    {
        target = 0;
        peace_time = NO_TIME;
        threat_count = 0;

        id = info!.ship;

        Pub.AI.SetPersonalityParams @params = new();
        @params.personalityValid = false;
        @params.stateGraph = Pub.StateGraph.get_state_graph("PLAYER", (Pub.StateGraph.Type)0);
        @params.contentCallback = null;
        @params.directiveCallback = null;
        Pub.AI.SubmitState(id, @params);
    }

    public void set_target(uint target)
    {
        this.target = target;

        uint type = 0;
        Pub.SpaceObj.GetType(target, ref type);

        MPlayer? player = FindPlayerByShip(get_id());
        if (player != null && (type & OBJ_JUMP_HOLE) != 0)
        {
            player.stats.visit_hole(target);

            uint system = 0;
            uint other = 0;
            Pub.SpaceObj.GetJumpTarget(target, ref system, ref other);
            player.stats.visit_hole(other);
        }
    }

    public void update(float time)
    {
        foreach (PlayerThreat threat in near_threats)
        {
            threat.unseen += time;
        }

        SystemInfo? sys = get_system();
        Vector position = get_position();
        foreach (NpcShip? npc in sys!.ships)
        {
            Vector offset = npc!.get_position() - position;
            if (offset.MagnitudeSquared() > THREAT_RANGE * THREAT_RANGE)
            {
                continue;
            }

            StdList<PlayerThreat>.Iterator it = near_threats.begin();
            while (it != near_threats.end() && it.Value.npc != npc)
            {
                ++it;
            }

            float attitude = 0.0f;
            if (it != near_threats.end())
            {
                if (Pub.SinglePlayer())
                {
                    Pub.Reputation.GetAttitude(npc.rep!.get_rep(), rep!.get_rep(), ref attitude);
                    if (attitude > REP_HOSTILE)
                    {
                        continue;
                    }
                }
                it.Value.time += time;
                it.Value.unseen = 0.0f;
            }
            else
            {
                Pub.Reputation.GetAttitude(npc.rep!.get_rep(), rep!.get_rep(), ref attitude);
                if (attitude <= REP_HOSTILE)
                {
                    near_threats.push_back(new PlayerThreat(npc, time));
                    threat_count++;
                }
            }
        }

        for (StdList<PlayerThreat>.Iterator it = near_threats.begin(); it != near_threats.end();)
        {
            if (it.Value.unseen != 0.0f)
            {
                it = near_threats.erase(it);
            }
            else
            {
                ++it;
            }
        }

        if (near_threats.empty())
        {
            if (in_combat)
            {
                in_combat = false;
                peace_time = Globals.GetGameTime();
                threat_count = 0;

                SystemInfo? system = get_system();
                if (system != null)
                {
                    system.set_ships_voices(true);
                }
            }
        }
        else if (!in_combat)
        {
            in_combat = true;
            peace_time = NO_TIME;

            SystemInfo? system = get_system();
            if (system != null)
            {
                system.set_ships_voices(false);
            }
        }
    }

    public double get_peace_time()
    {
        return peace_time;
    }

    public void reset_threats()
    {
        in_combat = false;
        peace_time = NO_TIME;
        threat_count = 0;
    }

    public int get_threat_count()
    {
        return threat_count;
    }
}

internal static partial class PlayerShip_cpp
{
    internal const float THREAT_RANGE = 2500.0f;
}
