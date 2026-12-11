
namespace Liberty.Game.Content;
using System.Collections.Generic;
using static Liberty.Game.Content.RepAttitudes_cpp;

public partial class SpaceSupport
{
    public void on_damage(DamageMessage? info)
    {
        ReactToDamage(info);
    }

    public void on_kill(ObjDistance? npc, uint killer)
    {
        if (ContentModule.Current.g_att_clamp)
        {
            return;
        }

        MPlayer? player = FindPlayerByShip(killer);
        if (player == null)
        {
            return;
        }

        int rep = 0;
        Pub.SpaceObj.GetRep(npc!.id, ref rep);
        uint faction = 0;
        Pub.Reputation.GetAffiliation(rep, ref faction);

        float change = GetEmpathyEvent(faction, EMPATHY_OBJECT_DESTRUCTION);
        if (change != REP_NEUTRAL)
        {
            ApplyBribe(player.get_rep(), change, faction, true);
        }
    }
}

public static partial class Globals
{
    public static void UpdateRepAttitudes()
    {
        bool multiplayer = !Pub.SinglePlayer();
        foreach (SystemInfo system in GetSystemInfos().Values)
        {
            foreach (MPlayer? player in system.get_players())
            {
                if (player!.ship != null)
                {
                    UpdatePlayerAttitudes(system, player, multiplayer);
                }
            }
        }
    }
}

internal static partial class RepAttitudes_cpp
{
    internal const float ANGER_PER_SECOND = 10.0f;
    internal const float ANGER_PER_DAMAGE = 50.0f;
    internal const float ANGER_WARN = 25.0f;
    internal const float ANGER_HOSTILE = 50.0f;
    internal const double ATTITUDE_EPSILON = 0.01;
    internal const ObjectType ANGRY_TYPES = OBJ_SHIPS | OBJ_SATELLITE | OBJ_STATION | OBJ_WEAPONS_PLATFORM | OBJ_DESTROYABLE_DEPOT | OBJ_MISSION_SATELLITE;
    internal const ObjectType ATTITUDE_TYPES = OBJ_SHIPS | OBJ_DOCKING_RING | OBJ_JUMP_GATE | OBJ_TRADELANE_RING | OBJ_STATION | OBJ_WEAPONS_PLATFORM | OBJ_DESTROYABLE_DEPOT;
    internal const float ATTITUDE_RANGE = 5000.0f;
    internal const uint MAX_OBJECTS = 32;
    internal const float HOSTILE_ATTITUDE = -0.6000000238418579f;

    internal static void ReactToDamage(DamageMessage? info)
    {
        DamageMessage hit = info!.Clone();
        if ((int)hit.cause < (int)DC_GUN || (int)hit.cause > (int)DC_MINE)
        {
            return;
        }
        if (FindPlayerByShip(hit.inflictor) == null || hit.inflictor == hit.@object)
        {
            return;
        }

        uint parent = 0;
        if (Pub.SpaceObj.GetSolarParent(hit.@object, ref parent))
        {
            hit.@object = parent;
        }

        ObjectType type = OBJ_NONE;
        if (hit.@object != 0)
        {
            Pub.SpaceObj.GetType(hit.@object, ref type);
            if ((type & ANGRY_TYPES) == 0)
            {
                return;
            }
        }

        int inflictor_rep = -1;
        Pub.SpaceObj.GetRep(hit.inflictor, ref inflictor_rep);
        uint inflictor_faction = unchecked((uint)(-1));
        Pub.Reputation.GetAffiliation(inflictor_rep, ref inflictor_faction);
        int victim_rep = -1;
        Pub.SpaceObj.GetRep(hit.@object, ref victim_rep);
        uint victim_faction = unchecked((uint)(-1));
        Pub.Reputation.GetAffiliation(victim_rep, ref victim_faction);

        if (type == OBJ_DESTROYABLE_DEPOT && hit.relativeHealth <= 0.0f && hit.equipType == EquipType.CARGO_POD)
        {
            ApplyBribe(inflictor_rep, -0.1f, victim_faction, true);
        }

        if (inflictor_rep == -1 || victim_rep == -1 ||
            (inflictor_faction == unchecked((uint)(-1)) && victim_faction == unchecked((uint)(-1))))
        {
            return;
        }

        float player_attitude = 0.0f;
        Pub.Reputation.GetAttitude(inflictor_rep, victim_rep, ref player_attitude);
        float attitude = 0.0f;
        Pub.Reputation.GetAttitude(victim_rep, inflictor_rep, ref attitude);
        if (player_attitude <= REP_HOSTILE || attitude <= REP_HOSTILE || attitude >= REP_FRIEND_MAXIMUM)
        {
            return;
        }

        double now = 0.0;
        Pub.GetRwTime(ref now);

        SystemInfo? system = GetSystemInfo(hit.system);
        ObjDistance? npc = system!.find_object(hit.inflictor);
        if (npc == null)
        {
            return;
        }

        if (Pub.SinglePlayer())
        {
            MPlayer? player = GetFirstPlayer();
            if (player != null && player.get_mission() != 0 && player.ship != null && player.ship.is_in_combat())
            {
                return;
            }
        }

        ObjDistance.Attacker? attacker = null;
        if (!npc.get_attacker(hit.@object, ref attacker))
        {
            return;
        }

        AngerMessage message = new();
        message.playerShip = hit.inflictor;
        message.@object = hit.@object;
        message.system = system.get_id();

        if ((int)hit.cause == (int)DC_MISSILE || (int)hit.cause == (int)DC_CRUISE_DISRUPTOR)
        {
            message.hostile = true;
            SendContentMessage(ALL_OBJECTS, CONTENT_MSG_FRIENDLY_FIRE, message);
            Pub.Reputation.SetAttitude(victim_rep, inflictor_rep, REP_HOSTILE_MAXIMUM);
            return;
        }

        float elapsed = (float)(now - attacker!.last_time);
        attacker.last_time = (float)now;
        if (attacker.ship != hit.@object)
        {
            attacker.ship = hit.@object;
            attacker.anger_time = (float)now;
            elapsed = 0.0f;
        }

        if (elapsed > 1.0)
        {
            attacker.anger_time = (float)now;
        }
        if ((float)(now - attacker.anger_time) > 1.0f)
        {
            attacker.anger_time = (float)now;
            attacker.anger += ANGER_PER_SECOND;
        }
        attacker.anger += hit.relativeDamage * ANGER_PER_DAMAGE;

        if (attacker.anger >= ANGER_HOSTILE && !attacker.hostile)
        {
            attacker.hostile = true;
            message.hostile = true;
            SendContentMessage(ALL_OBJECTS, CONTENT_MSG_FRIENDLY_FIRE, message);
            Pub.Reputation.SetAttitude(victim_rep, inflictor_rep, REP_HOSTILE_MAXIMUM);

            NpcShip? ship = system.find_npc_ship(hit.@object);
            if (ship != null && ship.leader != -1)
            {
                foreach (NpcShip? member in system.ships)
                {
                    if (member!.leader == ship.leader)
                    {
                        int rep = -1;
                        Pub.SpaceObj.GetRep(member.get_id(), ref rep);
                        Pub.Reputation.SetAttitude(rep, inflictor_rep, REP_HOSTILE_MAXIMUM);
                    }
                }
            }
        }
        else if (attacker.anger > ANGER_WARN && !attacker.warned)
        {
            attacker.warned = true;
            message.hostile = false;
            SendContentMessage(ALL_OBJECTS, CONTENT_MSG_FRIENDLY_FIRE, message);
        }
    }

    public partial class RepObject
    {
        public void clear()
        {
            valid = true;
            @object = 0;
            type = 0;
            affiliation = unchecked((uint)(-1));
            rep = -1;
            is_player = false;
            global::System.Array.Clear(attitudes);
        }

        public bool valid;
        public uint @object;
        public Vector position;
        public ObjectType type;
        public uint affiliation;
        public int rep;
        public bool is_player;
        public float[] attitudes = new float[32];
    }

    internal static void ReadRepObject(SystemInfo system, VectorSet<MPlayer?> players, bool multiplayer, uint id, RepObject @object)
    {
        @object.clear();
        @object.@object = id;
        foreach (MPlayer? player in players)
        {
            if (player!.ship != null && player.ship.get_id() == id)
            {
                @object.is_player = true;
            }
        }
        if (@object.@object == 0)
        {
            return;
        }

        bool skip = false;
        NpcShip? npc = system.find_npc_ship(id);
        if (npc != null)
        {
            if (!multiplayer && (npc.creation_type == 0 || npc.creation_type == 1))
            {
                skip = true;
            }
            if (npc.in_trade_lane())
            {
                skip = true;
            }
        }

        List<uint> left_alone = system.get_solars();
        if ((!multiplayer && left_alone.Contains(id)) || skip)
        {
            @object.valid = false;
            return;
        }

        Matrix3 orientation = default;
        bool located = Pub.SpaceObj.GetLocation(@object.@object, ref @object.position, ref orientation);
        @object.type = 0;
        Pub.SpaceObj.GetType(@object.@object, ref @object.type);
        bool has_rep = true;
        if ((@object.type & OBJ_SOLARS) == 0 || !(has_rep = Pub.SpaceObj.GetSolarRep(@object.@object, ref @object.rep)))
        {
            has_rep = Pub.SpaceObj.GetRep(@object.@object, ref @object.rep);
        }
        bool affiliated = Pub.Reputation.GetAffiliation(@object.rep, ref @object.affiliation);
        if (!located || !has_rep || !affiliated)
        {
            @object.@object = 0;
            @object.valid = false;
        }
    }

    internal static bool IsUsable(RepObject @object)
    {
        return @object.valid && @object.@object != 0;
    }

    internal static bool IsNear(RepObject a, RepObject b)
    {
        return global::System.MathF.Sqrt((a.position - b.position).MagnitudeSquared()) <= ATTITUDE_RANGE;
    }

    internal static void TakeSides(RepObject a, RepObject enemy, RepObject friend_object, uint system)
    {
        Pub.Reputation.SetAttitude(a.rep, enemy.rep, HOSTILE_ATTITUDE);

        ShipObjectMessage message = new();
        message.system = system;
        message.ship = a.@object;
        message.@object = friend_object.@object;
        SendContentMessage(ContentModule.Current.g_space_support_id, CONTENT_MSG_HELP, message);
    }

    internal static void UpdatePlayerAttitudes(SystemInfo system, MPlayer? player, bool multiplayer)
    {
        VectorSet<MPlayer?> players = system.get_players();
        Vector position = player!.ship!.get_position();
        global::System.Span<uint> ids = stackalloc uint[(int)MAX_OBJECTS];
        uint count = 0;
        Pub.System.ScanObjects(system.get_id(), ids, MAX_OBJECTS, position, ATTITUDE_RANGE, ATTITUDE_TYPES, ref count);
        RepObject[] objects = ContentModule.Current.s_objects;

        for (uint i = 0; i < count; i++)
        {
            ReadRepObject(system, players, multiplayer, ids[(int)i], objects[i]);
        }

        for (uint m = 0; m < count; m++)
        {
            if (!IsUsable(objects[m]))
            {
                continue;
            }
            for (uint j = 0; j < count; j++)
            {
                if (!IsUsable(objects[j]))
                {
                    continue;
                }
                if (m == j)
                {
                    objects[m].attitudes[j] = 0.0f;
                }
                else
                {
                    Pub.Reputation.GetAttitude(objects[m].rep, objects[j].rep, ref objects[m].attitudes[j]);
                }
            }
        }

        for (uint n = 0; n < count; n++)
        {
            RepObject a = objects[n];
            if (!IsUsable(a) || a.affiliation == unchecked((uint)(-1)))
            {
                continue;
            }

            for (uint j = 0; j < count; j++)
            {
                RepObject b = objects[j];
                if (n == j || !IsUsable(b) || !IsNear(a, b))
                {
                    continue;
                }

                float a_to_b = a.attitudes[j];
                if (a_to_b < REP_FRIENDLY)
                {
                    continue;
                }

                for (uint k = 0; k < count; k++)
                {
                    RepObject c = objects[k];
                    if (j == k || !IsUsable(c))
                    {
                        continue;
                    }
                    if ((b.is_player && c.is_player) ||
                        (b.affiliation == unchecked((uint)(-1)) && c.affiliation == unchecked((uint)(-1))))
                    {
                        continue;
                    }
                    if ((a.type & OBJ_TRADELANE_RING) != 0 &&
                        ((b.type & OBJ_TRADELANE_RING) != 0 || (c.type & OBJ_TRADELANE_RING) != 0))
                    {
                        continue;
                    }
                    if (!IsNear(b, c))
                    {
                        continue;
                    }

                    float a_to_c = a.attitudes[k];
                    if (a_to_c < REP_HOSTILE)
                    {
                        continue;
                    }

                    bool hostile = c.affiliation == unchecked((uint)(-1)) ? b.attitudes[k] <= REP_HOSTILE :
                        c.attitudes[j] <= REP_HOSTILE;
                    if (!hostile)
                    {
                        continue;
                    }

                    bool a_likes_c = a_to_c >= REP_FRIENDLY;
                    if (b.affiliation == unchecked((uint)(-1)))
                    {
                        if (!a_likes_c)
                        {
                            continue;
                        }

                        float reputation = 0.0f;
                        Pub.Reputation.GetReputation(b.rep, c.affiliation, ref reputation);
                        bool unchanged = global::System.MathF.Abs(reputation - c.attitudes[j]) < ATTITUDE_EPSILON + ATTITUDE_EPSILON;
                        if (!unchanged)
                        {
                            if (a_to_b < REP_FRIEND_MAXIMUM)
                            {
                                TakeSides(a, b, c, system.get_id());
                            }
                        }
                        else if (a_to_c < REP_FRIEND_MAXIMUM)
                        {
                            TakeSides(a, c, b, system.get_id());
                        }
                    }
                    else if (!a_likes_c && a_to_c < REP_FRIEND_MAXIMUM && a_to_c > REP_HOSTILE)
                    {
                        TakeSides(a, c, b, system.get_id());
                    }
                }
            }
        }
    }
}

public sealed partial class ContentModule
{
    internal readonly RepAttitudes_cpp.RepObject[] s_objects = Arrays.New<RepAttitudes_cpp.RepObject>(32);
}
