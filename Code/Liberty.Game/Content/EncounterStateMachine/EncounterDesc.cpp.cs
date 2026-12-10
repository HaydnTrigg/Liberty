
namespace Liberty.Game.Content;
using static Liberty.Game.Content.EncounterDesc_cpp;

public partial class EncounterDesc
{
    public EncounterDesc(int kind)
    {
        mission = null;
        this.kind = kind;
        system = null;
        mc_costume = 0;
        voice = 0;
        offer_base = 0;
        offer_group = unchecked((uint)-1);
        enemy_group = unchecked((uint)-1);
        level = 0.0f;
        reward = 0;
        rep_hit = 0.0f;
        rep_reward = 0.0f;
        mission_type = 0;
    }

    protected virtual void Destruct()
    {
        failure_text.Delete();
        reward_text.Delete();
        title.Delete();
    }

    public void Delete() => Destruct();

    public virtual bool append_param(int param, FmtStr? text)
    {
        switch (param)
        {
            case 1:
                text!.append_rep_group(offer_group);
                return true;
            case 2:
                text!.append_rep_group(enemy_group);
                return true;
            case 7:
                text!.append_int((uint)reward);
                return true;
            case 8:
                text!.append_int((uint)FloatToInt(rep_reward * 100.0f));
                return true;
            case 9:
                text!.append_int((uint)FloatToInt(rep_hit * 100.0f));
                return true;
            case 11:
                text!.append_int((uint)FloatToInt(level));
                return true;
            case 12:
                text!.append_base(offer_base);
                return true;
            case 14:
            {
                uint name = 0;
                Pub.System.GetName(system!.get_id(), ref name);
                text!.append_string(name);
                return true;
            }
        }
        return false;
    }
}

public partial class EncounterDescRef
{
    public BattleEncounterDesc? Arrow()
    {
        return (BattleEncounterDesc?)desc;
    }
}

public partial class BattleEncounterDesc
{
    public BattleEncounterDesc(int kind) : base(kind)
    {
    }

    protected override void Destruct()
    {
        release_names();
        npc.Delete();
        main_battle.Delete();
        main_solars.Delete();
        pre_battle.Delete();
        spawner.Delete();
        base.Destruct();
    }

    public void release_names()
    {
        if (npc.name.strid == 0 && npc.call_sign.strid == 0)
        {
            return;
        }

        bool found = false;
        bool keep = false;
        foreach (BattleShipSpawner spawner in new BattleShipSpawner[] { pre_battle, main_battle })
        {
            for (StdVector<EncounterShipGroup>.Iterator group = spawner.groups.begin(); !found && group != spawner.groups.end();
                ++group)
            {
                foreach (EncounterShipSpawn ship in group.Value.ships)
                {
                    if (ship.name != null)
                    {
                        found = true;
                        keep = group.Value.spawned;
                        break;
                    }
                }
            }
        }
        if (found && keep)
        {
            return;
        }

        FactionNames? names = FindFactionNames(npc.affiliation);

        int letter = 0;
        int number = 0;
        GetCallSign(npc.name, npc.call_sign, ref letter, ref number);
        if (letter != 0 && number != 0)
        {
            names!.release_name(letter, number, true);
        }
        else
        {
            int ship_name = 0;
            GetLargeShipName(npc.name, npc.call_sign, ref ship_name);
            if (ship_name != 0)
            {
                names!.release_large_ship_name((uint)ship_name, true);
            }
        }

        int first = 0;
        GetFirstName(npc.name, npc.call_sign, ref first);
        int last = -1;
        GetLastName(npc.name, npc.call_sign, ref last);
        names!.release_formation(first, last, true);
    }

    public static void count_loot(EncounterShipGroups groups, ref VignetteCriticalLoot? loot, ref int count)
    {
        foreach (EncounterShipGroup group in groups)
        {
            foreach (EncounterShipSpawn ship in group.ships)
            {
                foreach (EncounterObjectPart part in ship.parts)
                {
                    if (part.kind == PART_CRITICAL_LOOT)
                    {
                        loot = part.critical_loot;
                        count += (int)part.loot.count;
                        if (count > 1)
                        {
                            break;
                        }
                    }
                }
            }
        }
    }

    public override bool append_param(int param, FmtStr? text)
    {
        if (base.append_param(param, text))
        {
            return true;
        }

        switch (param)
        {
            case 3:
                foreach (EncounterSolarGroup group in main_solars.groups)
                {
                    if (group.kind == 0)
                    {
                        text!.append_installation(group.solar!.string_id);
                        return true;
                    }
                }
                break;

            case 4:
            {
                int count = 0;
                KillableSolar? solar = null;
                foreach (EncounterSolarGroup group in main_solars.groups)
                {
                    if (group.kind == 1 || group.kind == 2)
                    {
                        solar = group.solar;
                        if (++count > 1)
                        {
                            text!.append_installation(solar!.string_id + 1);
                            return true;
                        }
                    }
                }
                if (count != 0)
                {
                    text!.append_installation(solar!.string_id);
                    return true;
                }
                break;
            }

            case 5:
            {
                VignetteCriticalLoot? loot = null;
                int count = 0;
                count_loot(pre_battle.groups, ref loot, ref count);
                if (count <= 1)
                {
                    count_loot(main_battle.groups, ref loot, ref count);
                    if (count <= 1)
                    {
                        foreach (EncounterSolarGroup group in main_solars.groups)
                        {
                            foreach (EncounterObjectPart part in group.parts)
                            {
                                if (part.kind == PART_CRITICAL_LOOT)
                                {
                                    loot = part.critical_loot;
                                    count += (int)part.loot.count;
                                    if (count > 1)
                                    {
                                        break;
                                    }
                                }
                            }
                        }
                    }
                }
                if (count == 0)
                {
                    return false;
                }
                text!.append_loot(loot!.name);
                return true;
            }

            case 6:
            {
                int letter = 0;
                int number = 0;
                GetCallSign(npc.name, npc.call_sign, ref letter, ref number);
                if (letter != 0 && number != 0)
                {
                    text!.append_string((uint)letter);
                    text.append_string((uint)number);
                    return true;
                }

                int ship_name = 0;
                GetLargeShipName(npc.name, npc.call_sign, ref ship_name);
                if (ship_name == 0)
                {
                    break;
                }
                text!.append_string(FindFactionNames(npc.affiliation)!.get_large_ship_desig());
                text.append_string((uint)ship_name);
                return true;
            }

            case 13:
            {
                Vector position = pre_battle.active ? pre_battle.position
                    : main_battle.active ? main_battle.position : main_solars.position;
                text!.append_zone_id(GetVignetteZone(system, position));
                return true;
            }
        }

        return false;
    }
}

public static partial class Globals
{
    public static bool CreateEncounter(EncounterDesc? desc, ref EncounterGroup? group)
    {
        EncounterGroup? encounter = null;
        if (desc!.kind > 0 && desc.kind <= 3)
        {
            encounter = new BattleEncounter(desc);
        }
        group = encounter;
        return encounter != null;
    }
}

public partial class EncounterShipGroup
{
    private static int ctor_last_id = 0;

    public EncounterShipGroup()
    {
        required = true;
        spawned = false;
        ends_ship_objectives = false;
        spawn_kind = SPAWN_WITH_PREVIOUS;
        spawn_value = -1;
        system = null;
        attitude = ENCOUNTER_NO_ATTITUDE;
        queue = 0;
        dock_index = -1;
        formation = new ID_String("transport_liberty");
        id = ++ctor_last_id;
    }
}

public partial class EncounterCommLine
{
    public EncounterCommLine() : base(null)
    {
        speaker = 0;
        audience = 0;
        ready = false;
    }

    public override GcsCopyableLine? clone()
    {
        return Clone();
    }

    public override bool can_send()
    {
        return base.can_send() && ready;
    }
}

public partial class GcsCopyableSequence
{
    public virtual void clone_lines()
    {
        StdVector<GcsLine?> copies = new();
        foreach (GcsLine? line in lines)
        {
            copies.push_back(((GcsCopyableLine)line!).clone());
        }
        lines.CopyFrom(copies);
    }
}

public partial class EncounterCondition
{
    public override bool is_valid()
    {
        if (!started)
        {
            return false;
        }
        foreach (GcsLine? line in lines)
        {
            if (!line!.can_send())
            {
                return false;
            }
        }
        return true;
    }

    public override GcsCopyableSequence? clone()
    {
        EncounterCondition copy = Clone();
        copy.clone_lines();
        return copy;
    }
}

public partial class EncounterSpawner
{
    public EncounterSpawner()
    {
        MessageHandler.Construct(this, g_message_router);
        active = false;
    }

    public void start_conditions(int @event, EncounterGroup? group, MPlayer? player)
    {
        foreach (EncounterCondition condition in conditions)
        {
            if (condition.@event == @event)
            {
                prepare(condition, group, player);

                EncounterRuleMessage message = new(MSG_ENCOUNTER_RULE, condition);
                send_delayed_message(message, condition.delay, group!.get_id());
                message.Delete();
            }
        }
    }

    public void prepare(EncounterCondition? condition, EncounterGroup? group, MPlayer? player)
    {
        condition!.started = true;

        foreach (GcsLine? it in condition.lines)
        {
            EncounterCommLine line = (EncounterCommLine)it!;
            line.lines.clear();
            line.clients.clear();
            test_rule(true, line, group, player);
            test_rule(false, line, group, player);

            uint voice = line.get_voice();
            string variant = GetLineVariant(line.line, "-", voice);
            line.lines.push_back(Pub.GetNicknameId(variant));
            line.text = 19001;
            line.ready = true;
        }
    }

    public virtual bool test_rule(bool done, EncounterCommLine? rule, EncounterGroup? group, MPlayer? player)
    {
        return group!.test_rule(done, rule, player);
    }
}

public partial class BattleShipSpawner
{
    public override bool test_rule(bool done, EncounterCommLine? rule, EncounterGroup? group, MPlayer? player)
    {
        if (done)
        {
            return base.test_rule(true, rule, group, player);
        }
        if (rule!.audience != COMM_PLAYERS_IN_RANGE && rule.audience != COMM_PLAYERS_OUT_OF_RANGE)
        {
            return base.test_rule(false, rule, group, player);
        }
        if (player == null)
        {
            return base.test_rule(true, rule, group, null);
        }

        bool in_range = rule.audience == COMM_PLAYERS_IN_RANGE;
        StdVector<MPlayer?> players = group!.mission!.get_players();
        rule.clients.reserve(players.size());

        Vector position = player.get_ship()!.get_position();
        foreach (MPlayer? other in players)
        {
            if (other!.get_ship() == null)
            {
                continue;
            }
            float distance = (other.get_ship()!.get_position() - position).MagnitudeSquared();
            if (in_range ? distance < BATTLE_COMM_RANGE_SQUARED : distance > BATTLE_COMM_RANGE_SQUARED)
            {
                rule.clients.push_back(other.get_client());
            }
        }
        return true;
    }
}

public partial class MainBattleSolarSpawner
{
    public override bool test_rule(bool done, EncounterCommLine? rule, EncounterGroup? group, MPlayer? player)
    {
        if (done)
        {
            return base.test_rule(true, rule, group, player);
        }
        if (rule!.audience != COMM_PLAYERS_IN_RANGE && rule.audience != COMM_PLAYERS_OUT_OF_RANGE)
        {
            return base.test_rule(false, rule, group, player);
        }
        if (player == null)
        {
            return base.test_rule(false, rule, group, null);
        }

        bool in_range = rule.audience == COMM_PLAYERS_IN_RANGE;
        StdVector<MPlayer?> players = group!.mission!.get_players();
        rule.clients.reserve(players.size());

        Vector position = player.get_ship()!.get_position();
        foreach (MPlayer? other in players)
        {
            if (other!.get_ship() == null)
            {
                continue;
            }
            float distance = (other.get_ship()!.get_position() - position).MagnitudeSquared();
            if (in_range ? distance <= BATTLE_COMM_RANGE_SQUARED : distance > BATTLE_COMM_RANGE_SQUARED)
            {
                rule.clients.push_back(other.get_client());
            }
        }
        return true;
    }
}

internal static partial class EncounterDesc_cpp
{
}
