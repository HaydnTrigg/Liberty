
namespace Liberty.Game.Content;
using System.Collections.Generic;
using System.Collections.Immutable;
using static Liberty.Game.Content.VignetteStages_cpp;

public partial class VignetteStage
{
    public virtual bool decided()
    {
        return destroy_solars || assassinate || destroy_ships || loot_item;
    }

    private static readonly uint ID_RANDOM_MISSION = CreateID("random_mission");
    private static readonly uint ID_DESTROY_SOLARS = CreateID("destroy_solars_mission");
    private static readonly uint ID_ASSASSINATE = CreateID("assassinate_mission");
    private static readonly uint ID_DESTROY_SHIPS = CreateID("destroy_ships_mission");
    private static readonly uint ID_LOOT_ITEM = CreateID("loot_item_mission");

    public virtual bool select(VignetteNode node, bool branch)
    {
        if (!branch)
        {
            return false;
        }

        uint id = node.nickname.id;
        if (id == ID_RANDOM_MISSION)
        {
        }
        else if (id == ID_DESTROY_SOLARS)
        {
            destroy_solars = true;
        }
        else if (id == ID_ASSASSINATE)
        {
            assassinate = true;
        }
        else if (id == ID_DESTROY_SHIPS)
        {
            destroy_ships = true;
        }
        else if (id == ID_LOOT_ITEM)
        {
            loot_item = true;
        }
        else
        {
            return false;
        }
        return true;
    }

    public virtual VignetteStage? next()
    {
        if (destroy_solars)
        {
            return new VignetteDestroySolarsStage(this);
        }
        if (assassinate)
        {
            return new VignetteAssassinateStage(this);
        }
        if (destroy_ships || loot_item)
        {
            return new VignetteFinalStage();
        }
        return null;
    }

    public virtual bool create(VignetteParams @params, RefPtr<EncounterDesc> desc)
    {
        desc.release();
        return false;
    }
}

public partial class VignetteDestroySolarsStage
{
    public void clear()
    {
        big_solar = false;
        pk_big_solar = false;
        defensive_solars = false;
        pk_defensive_solars = false;
        cavalry = false;
        pk_hostile_ships = false;
        hostile_ships_at_installation = false;
        hostile_ships_after_30_s = false;
        hostile_waves = false;
        friendly_ships_at_installation = false;
        friendly_ships_after_30_s = false;
    }

    private static readonly ImmutableArray<(uint id, global::System.Action<VignetteDestroySolarsStage>? set)> DECISIONS =
    [
        new(CreateID("big_solar"), stage => stage.big_solar = true),
        new(CreateID("pk_big_solar"), stage => stage.pk_big_solar = true),
        new(CreateID("defensive_solars"), stage => stage.defensive_solars = true),
        new(CreateID("pk_defensive_solars"), stage => stage.pk_defensive_solars = true),
        new(CreateID("cavalry"), stage => stage.cavalry = true),
        new(CreateID("hostile_ships"), null),
        new(CreateID("pk_hostile_ships"), stage => stage.pk_hostile_ships = true),
        new(CreateID("hostile_ships_at_installation"), stage => stage.hostile_ships_at_installation = true),
        new(CreateID("hostile_ships_after_30_s"), stage => stage.hostile_ships_after_30_s = true),
        new(CreateID("hostile_waves"), stage => stage.hostile_waves = true),
        new(CreateID("friendly_ships"), null),
        new(CreateID("friendly_ships_at_installation"), stage => stage.friendly_ships_at_installation = true),
        new(CreateID("friendly_ships_after_30_s"), stage => stage.friendly_ships_after_30_s = true),
        new(CreateID("friendly_waves"), null),
    ];

    public override bool select(VignetteNode node, bool branch)
    {
        if (!branch)
        {
            return false;
        }

        foreach ((uint id, global::System.Action<VignetteDestroySolarsStage>? set) in DECISIONS)
        {
            if (node.nickname.id == id)
            {
                set?.Invoke(this);
                return true;
            }
        }
        return node.nickname.id == NODE_BRANCH;
    }

    public override VignetteStage? next()
    {
        if (cavalry)
        {
            return new VignetteCavalryStage();
        }
        return null;
    }

    public override bool create(VignetteParams @params, RefPtr<EncounterDesc> desc)
    {
        RefPtr<BattleEncounterDesc> battle = new(new BattleEncounterDesc(1));
        ((RefCounted)battle.@object!).Release();
        battle.@object.spawner.active = true;
        battle.@object.mission_type = 1;

        bool ok = create_solars(@params, battle.@object.main_solars);

        Vector position = @params.position;
        BattleShipSpawner spawner = battle.@object.main_battle;
        spawner.position = position;

        float waves = ((hostile_ships_at_installation ? 1 : 0) + (hostile_ships_after_30_s ? 1 : 0)) + (hostile_waves ? 1 : 0) * 0.5f;
        float difficulty = 0.6f / (1.0f < waves ? waves : 1.0f) * @params.difficulty;
        float half = difficulty * 0.5f;

        if (hostile_ships_at_installation)
        {
            VignetteWave wave = new();
            wave.required = pk_hostile_ships;
            wave.must_kill = pk_hostile_ships;
            PickShipChoice(wave.choice, difficulty, @params.enemy_group);
            ok &= CreateVignetteWave(@params, spawner, wave, position, false, null);
        }

        if (friendly_ships_at_installation)
        {
            VignetteWave wave = new();
            wave.spawn_kind = SPAWN_AFTER_START;
            wave.spawn_value = 1;
            PickShipChoice(wave.choice, half, @params.offer_group);
            ok &= CreateVignetteWave(@params, spawner, EscortWave(wave), position, true, null);
        }

        if (hostile_ships_after_30_s)
        {
            VignetteWave wave = new();
            wave.required = pk_hostile_ships;
            wave.must_kill = pk_hostile_ships;
            if (hostile_ships_at_installation)
            {
                wave.spawn_kind = SPAWN_SHIPS_LEFT;
                wave.spawn_value = 1;
            }
            else
            {
                wave.spawn_kind = SPAWN_AFTER_START;
                wave.spawn_value = 8;
            }
            PickShipChoice(wave.choice, difficulty, @params.enemy_group);
            ok &= CreateVignetteWave(@params, spawner, wave, position, false, null);
        }

        if (friendly_ships_after_30_s)
        {
            VignetteWave wave = new();
            wave.spawn_kind = SPAWN_AFTER_START;
            wave.spawn_value = 9;
            PickShipChoice(wave.choice, half, @params.offer_group);
            ok &= CreateVignetteWave(@params, spawner, EscortWave(wave), position, true, null);
        }

        if (hostile_waves)
        {
            VignetteWave wave = new();
            wave.must_kill = pk_hostile_ships;
            if ((hostile_ships_at_installation || hostile_ships_after_30_s) && GameRandom.Next(2) != 0)
            {
                wave.spawn_kind = SPAWN_SHIPS_LEFT;
                wave.spawn_value = 1;
            }
            else
            {
                wave.spawn_kind = SPAWN_AFTER_START;
                wave.spawn_value = 240;
            }
            PickShipChoice(wave.choice, difficulty, @params.enemy_group);
            ok &= CreateVignetteWave(@params, spawner, wave, position, false, null);
        }

        desc.CopyFrom(battle);
        battle.release();
        return ok;
    }

    public bool create_solars(VignetteParams @params, MainBattleSolarSpawner spawner)
    {
        spawner.position = @params.position;
        spawner.active = true;

        VectorSet<uint> kinds = new();
        if (big_solar)
        {
            kinds.AddUnique(0);
        }
        if (defensive_solars)
        {
            kinds.AddUnique(1);
        }

        SolarFormation? formation = PickSolarFormation(kinds);
        if (formation == null)
        {
            return false;
        }

        ZoneProperties zone = ZoneProperties.NONE;
        Pub.System.GetNestedProperties(@params.system, @params.position, ref zone);

        List<(KillableSolar? solar, float weight)> solars = new();
        foreach (uint kind in kinds)
        {
            float difficulty = @params.difficulty;
            switch (kind)
            {
                case 0:
                    if (hostile_ships_at_installation)
                    {
                        difficulty *= 0.4f;
                    }
                    if (defensive_solars)
                    {
                        difficulty *= 0.6f;
                    }
                    break;
                case 1:
                    if (hostile_ships_at_installation)
                    {
                        difficulty *= 0.4f;
                    }
                    if (big_solar)
                    {
                        difficulty *= 1.0f - 0.6f;
                    }
                    break;
            }

            KillableSolar? solar = PickKillableSolar(@params.enemy_group, (int)kind, zone, difficulty);
            if (solar == null)
            {
                return false;
            }
            solars.Add((solar, difficulty));
        }

        AddSolarGroups(@params, @params.enemy_group, @params.difficulty, formation, solars, pk_big_solar, pk_defensive_solars,
            spawner.groups);
        return true;
    }
}

public partial class VignetteAssassinateStage
{
    public void clear()
    {
        assassinate_ship = false;
        target_drops_critical_loot = false;
        bring_back_loot = false;
        tractor_in_loot = false;
        destroy_loot = false;
        pre_battle = false;
        target_spawns_at_pre_battle = false;
        pre_battle_non_target_wave = false;
        pre_battle_wave_runs = false;
        defensive_solars_at_main_battle = false;
        target_spawns_at_main_battle = false;
        main_battle_non_target_wave = false;
        wave_just_after_main_battle_starts = false;
        continuous_reenforcements = false;
        pk_all_ships = false;
        pre_battle_wave_2 = false;
        main_battle_wave_1 = false;
        main_battle_wave_2 = false;
        friendly_ships_at_main_battle = false;
        friendly_ships_after_30_s = false;
        friendly_ships_come_in_to_whoop_up = false;
    }

    private static readonly ImmutableArray<(uint id, global::System.Action<VignetteAssassinateStage>? set)> DECISIONS =
    [
        new(CreateID("assassinate_ship"), stage => stage.assassinate_ship = true),
        new(CreateID("assassinate_solar"), null),
        new(CreateID("target_drops_critical_loot"), stage => stage.target_drops_critical_loot = true),
        new(CreateID("bring_back_loot"), stage => stage.bring_back_loot = true),
        new(CreateID("tractor_in_loot"), stage => stage.tractor_in_loot = true),
        new(CreateID("destroy_loot"), stage => stage.destroy_loot = true),
        new(CreateID("target_spawns_with_wave"), null),
        new(CreateID("pre_battle"), stage => stage.pre_battle = true),
        new(CreateID("target_spawns_at_pre_battle"), stage => stage.target_spawns_at_pre_battle = true),
        new(CreateID("pre_battle_non_target_wave"), stage => stage.pre_battle_non_target_wave = true),
        new(CreateID("pre_battle_wave_runs"), stage => stage.pre_battle_wave_runs = true),
        new(CreateID("pk_pre_battle_wave"), null),
        new(CreateID("target_runs_to_main_battle"), null),
        new(CreateID("main_battle"), null),
        new(CreateID("defensive_solars_at_main_battle"), stage => stage.defensive_solars_at_main_battle = true),
        new(CreateID("target_spawns_at_main_battle"), stage => stage.target_spawns_at_main_battle = true),
        new(CreateID("main_battle_non_target_wave"), stage => stage.main_battle_non_target_wave = true),
        new(CreateID("wave_just_after_main_battle_starts"),
            stage => stage.wave_just_after_main_battle_starts = true),
        new(CreateID("continuous_reenforcements"), stage => stage.continuous_reenforcements = true),
        new(CreateID("pk_all_ships"), stage => stage.pk_all_ships = true),
        new(CreateID("pre_battle_wave_1"), null),
        new(CreateID("pre_battle_wave_2"), stage => stage.pre_battle_wave_2 = true),
        new(CreateID("main_battle_wave_1"), stage => stage.main_battle_wave_1 = true),
        new(CreateID("main_battle_wave_2"), stage => stage.main_battle_wave_2 = true),
        new(CreateID("friendly_ships_at_main_battle"), stage => stage.friendly_ships_at_main_battle = true),
        new(CreateID("friendly_ships_after_30_s"), stage => stage.friendly_ships_after_30_s = true),
        new(CreateID("friendly_ships_come_in_to_whoop_up"),
            stage => stage.friendly_ships_come_in_to_whoop_up = true),
    ];

    public override bool select(VignetteNode node, bool branch)
    {
        if (!branch)
        {
            return false;
        }

        foreach ((uint id, global::System.Action<VignetteAssassinateStage>? set) in DECISIONS)
        {
            if (node.nickname.id == id)
            {
                set?.Invoke(this);
                return true;
            }
        }
        return node.nickname.id == NODE_BRANCH;
    }

    public override bool create(VignetteParams @params, RefPtr<EncounterDesc> desc)
    {
        RefPtr<BattleEncounterDesc> battle = new(new BattleEncounterDesc(assassinate_ship ? 2 : 3));
        ((RefCounted)battle.@object!).Release();
        battle.@object.spawner.active = true;

        if (assassinate_ship)
        {
            if (bring_back_loot)
            {
                battle.@object.mission_type = 4;
            }
            else if (tractor_in_loot)
            {
                battle.@object.mission_type = 5;
            }
            else if (destroy_loot)
            {
                battle.@object.mission_type = 3;
            }
            else
            {
                battle.@object.mission_type = 2;
            }
        }
        else
        {
            battle.@object.mission_type = 0;
        }

        VignetteParams params_copy = @params.Clone();
        if (target_drops_critical_loot && bring_back_loot)
        {
            params_copy.difficulty *= 0.9f;
        }

        if (assassinate_ship)
        {
            FactionNames? names = FindFactionNames(params_copy.enemy_group);
            if (names == null || names.male_names.empty())
            {
                battle.release();
                return false;
            }
            battle.@object.npc.gender = 1;
            if (!CreateNpcName(params_copy.enemy_group, new NpcNameInfo(), battle.@object.npc, true))
            {
                battle.release();
                return false;
            }
        }

        int pre_waves = 0;
        if (pre_battle)
        {
            if (pk_all_ships)
            {
                pre_waves = (pre_battle_wave_2 ? 1 : 0) + 1;
            }
            else
            {
                pre_waves = (pre_battle_non_target_wave ? 1 : 0) + (target_spawns_at_pre_battle ? 1 : 0);
            }
        }

        int main_waves;
        if (pk_all_ships)
        {
            main_waves = (continuous_reenforcements ? 1 : 0) + (main_battle_wave_2 ? 1 : 0) * 2;
        }
        else
        {
            main_waves = (continuous_reenforcements ? 1 : 0) + (wave_just_after_main_battle_starts ? 1 : 0) +
                (main_battle_non_target_wave ? 1 : 0) + (target_spawns_at_main_battle ? 1 : 0);
        }

        int waves = pre_waves + main_waves;
        float difficulty = 0.0f;
        if (waves != 0)
        {
            difficulty = params_copy.difficulty / ((waves + 1.0f) * 0.5f);
        }

        bool ok = true;
        if (pre_battle)
        {
            ok &= create_pre_battle(params_copy, battle.@object.pre_battle, difficulty, battle.@object.npc);
        }
        ok &= create_main_battle(params_copy, battle.@object.main_battle, difficulty, battle.@object.main_solars, battle.@object.npc);

        desc.CopyFrom(battle);
        battle.release();
        return ok;
    }

    public bool add_defensive_solars(VignetteParams @params, MainBattleSolarSpawner spawner)
    {
        int count = GameRandom.Next(1, 4);

        spawner.active = true;
        spawner.position = @params.position;

        VectorSet<uint> kinds = new();
        kinds.AddUnique(1);

        SolarFormation? formation = PickSolarFormation(kinds);
        if (formation == null)
        {
            return false;
        }

        ZoneProperties zone = ZoneProperties.NONE;
        Pub.System.GetNestedProperties(@params.system, @params.position, ref zone);

        float amount = @params.difficulty * 0.25f;
        float weight = amount / count;
        KillableSolar? solar = PickKillableSolar(@params.enemy_group, 1, zone, weight);
        if (solar == null)
        {
            return false;
        }

        List<(KillableSolar? solar, float weight)> solars = new();
        solars.Add((solar, weight));
        AddSolarGroups(@params, @params.enemy_group, amount, formation, solars, false, false, spawner.groups);
        return true;
    }

    public bool create_pre_battle(VignetteParams @params, PreBattleSpawner spawner, float difficulty, NpcRepInfo? name)
    {
        bool ok = true;
        int end_kind = 0;
        int end_value = -1;
        Vector position = @params.position +
            random_inside_ring(PRE_BATTLE_DISTANCE, PRE_BATTLE_DISTANCE - 500.0f, 300.0f);

        spawner.position = position;

        if (pk_all_ships)
        {
            if (pre_battle_wave_runs)
            {
                end_kind = 2;
                end_value = 1;
            }

            VignetteWave wave = new(true, false, true, false, false);
            PickShipChoice(wave.choice, difficulty, @params.enemy_group);
            ok = CreateVignetteWave(@params, spawner, wave, position, false, null);

            if (pre_battle_wave_2)
            {
                wave.spawn_kind = SPAWN_SHIPS_LEFT;
                wave.spawn_value = 1;
                PickShipChoice(wave.choice, difficulty, @params.enemy_group);
                ok &= CreateVignetteWave(@params, spawner, wave, position, false, null);
            }
        }
        else
        {
            if (pre_battle_non_target_wave)
            {
                VignetteWave wave = new(true, false, true, false, false);
                if (!target_spawns_at_pre_battle)
                {
                    if (pre_battle_wave_runs)
                    {
                        end_kind = 2;
                        end_value = 1;
                    }
                    else
                    {
                        end_kind = 0;
                    }
                }
                PickShipChoice(wave.choice, difficulty, @params.enemy_group);
                ok = CreateVignetteWave(@params, spawner, wave, position, false, null);
            }

            if (target_spawns_at_pre_battle)
            {
                VignetteWave wave = new(true, true, false, true, target_drops_critical_loot);
                if (target_drops_critical_loot)
                {
                    wave.loot = CriticalLootGoal(bring_back_loot, tractor_in_loot, destroy_loot);
                }

                if (pre_battle_non_target_wave)
                {
                    if (spawner.groups[^1].ships.Count > 1)
                    {
                        wave.spawn_kind = SPAWN_SHIPS_LEFT;
                        wave.spawn_value = 1;
                    }
                    else
                    {
                        wave.spawn_kind = SPAWN_AFTER_PREVIOUS;
                        wave.spawn_value = 8;
                    }
                }
                else
                {
                    wave.spawn_kind = SPAWN_WITH_PREVIOUS;
                }

                end_kind = 3;
                end_value = 99;
                PickShipChoice(wave.choice, difficulty * 1.5f, @params.enemy_group);
                ok &= CreateVignetteWave(@params, spawner, wave, position, false, name);
            }
        }

        spawner.end_kind = end_kind;
        spawner.end_value = end_value;
        return ok;
    }

    public bool create_main_battle(VignetteParams @params, BattleShipSpawner spawner, float difficulty, MainBattleSolarSpawner solars, NpcRepInfo? name)
    {
        bool ok = true;
        Vector position = @params.position;

        if (defensive_solars_at_main_battle)
        {
            ok = add_defensive_solars(@params, solars);
        }

        float half = difficulty * 0.5f;
        spawner.position = @params.position;

        if (pk_all_ships)
        {
            VignetteWave wave = new(true, false, true, false, false);
            VignetteWave escort = new(false, false, false, false, false);
            escort.spawn_kind = SPAWN_AFTER_PREVIOUS;
            escort.spawn_value = 1;

            if (main_battle_wave_1)
            {
                PickShipChoice(wave.choice, difficulty, @params.enemy_group);
                ok &= CreateVignetteWave(@params, spawner, wave, position, false, null);
            }

            if (friendly_ships_at_main_battle)
            {
                PickShipChoice(escort.choice, half, @params.offer_group);
                ok &= CreateVignetteWave(@params, spawner, EscortWave(escort), position, true, null);
            }

            if (main_battle_wave_2)
            {
                if (main_battle_wave_1)
                {
                    wave.spawn_kind = SPAWN_SHIPS_LEFT;
                    wave.spawn_value = 1;
                }
                else
                {
                    wave.spawn_kind = SPAWN_AFTER_START;
                    wave.spawn_value = 8;
                }
                PickShipChoice(wave.choice, difficulty, @params.enemy_group);
                ok &= CreateVignetteWave(@params, spawner, wave, position, false, null);
            }

            if (friendly_ships_after_30_s)
            {
                escort.spawn_kind = SPAWN_AFTER_START;
                escort.spawn_value = 60;
                PickShipChoice(escort.choice, half, @params.offer_group);
                ok &= CreateVignetteWave(@params, spawner, EscortWave(escort), position, true, null);
            }

            if (continuous_reenforcements)
            {
                wave.required = false;
                wave.must_kill = true;
                wave.spawn_kind = SPAWN_AFTER_PREVIOUS;
                wave.spawn_value = 240;
                PickShipChoice(wave.choice, difficulty, @params.enemy_group);
                ok &= CreateVignetteWave(@params, spawner, wave, position, false, null);
                return ok;
            }

            if (friendly_ships_come_in_to_whoop_up)
            {
                escort.spawn_kind = SPAWN_AFTER_PREVIOUS;
                escort.spawn_value = 9;
                PickShipChoice(escort.choice, half, @params.offer_group);
                ok &= CreateVignetteWave(@params, spawner, EscortWave(escort), position, true, null);
                escort.spawn_value = 25;
                ok &= CreateVignetteWave(@params, spawner, EscortWave(escort), position, true, null);
                ok &= CreateVignetteWave(@params, spawner, EscortWave(escort), position, true, null);
            }
            return ok;
        }

        if (main_battle_non_target_wave)
        {
            VignetteWave wave = new();
            wave.required = target_spawns_at_main_battle;
            wave.must_kill = target_spawns_at_main_battle;
            PickShipChoice(wave.choice, difficulty, @params.enemy_group);
            ok &= CreateVignetteWave(@params, spawner, wave, position, false, null);
        }

        if (target_spawns_at_main_battle)
        {
            VignetteWave wave = new(true, true, false, true, false);
            if (main_battle_non_target_wave)
            {
                wave.spawn_kind = SPAWN_AFTER_PREVIOUS;
                wave.spawn_value = 45;
            }
            else
            {
                wave.spawn_kind = SPAWN_WITH_PREVIOUS;
            }

            wave.critical_loot = target_drops_critical_loot;
            if (target_drops_critical_loot)
            {
                wave.loot = CriticalLootGoal(bring_back_loot, tractor_in_loot, destroy_loot);
            }

            float target_difficulty = difficulty * 1.5f;
            if (!main_battle_non_target_wave)
            {
                target_difficulty = target_difficulty * 1.3f;
            }
            PickShipChoice(wave.choice, target_difficulty, @params.enemy_group);
            ok &= CreateVignetteWave(@params, spawner, wave, position, false, name);
        }

        if (wave_just_after_main_battle_starts)
        {
            VignetteWave wave = new();
            wave.spawn_kind = SPAWN_AFTER_PREVIOUS;
            wave.spawn_value = 240;
            PickShipChoice(wave.choice, difficulty, @params.enemy_group);
            ok &= CreateVignetteWave(@params, spawner, wave, position, false, null);
        }

        if (continuous_reenforcements)
        {
            VignetteWave wave = new();
            wave.spawn_kind = SPAWN_AFTER_PREVIOUS;
            wave.spawn_value = 120;
            PickShipChoice(wave.choice, difficulty, @params.enemy_group);
            ok &= CreateVignetteWave(@params, spawner, wave, position, false, null);
        }

        return ok;
    }
}

public static partial class Globals
{
    public static bool CreateVignetteWave(VignetteParams @params, BattleShipSpawner spawner, VignetteWave wave, in Vector position, bool friendly, NpcRepInfo? name)
    {
        spawner.active = true;

        uint faction = friendly ? @params.offer_group : @params.enemy_group;

        EncounterShipGroup group = new();
        spawner.groups.Add(group);
        group.required = wave.required;
        group.ends_ship_objectives = wave.ends_ship_objectives;
        group.spawn_kind = wave.spawn_kind;
        group.spawn_value = wave.spawn_value;
        group.transform.Translation = position;
        group.attitude = friendly ? 0.9f : -0.9f;
        group.system = GetSystemInfo(@params.system);

        EncounterObjectFlags first_flags = EncounterObjectFlags.None;
        EncounterObjectFlags flags = EncounterObjectFlags.None;
        if (wave.must_kill)
        {
            first_flags = EncounterObjectFlags.Target;
            flags = EncounterObjectFlags.Target;
        }
        if (wave.target)
        {
            first_flags = EncounterObjectFlags.Target;
            flags = EncounterObjectFlags.None;
        }

        BonusLoot? bonus = null;
        if (!wave.critical_loot && Globals.RandomFraction() < GetBonusLootChance())
        {
            bonus = PickBonusLoot(@params.enemy_group, @params.difficulty);
        }

        EncounterObjectPart part = new();
        EncounterObjectPart? loot = null;
        if (wave.critical_loot || bonus != null)
        {
            part.loot.canAITractor = false;
            if (wave.critical_loot)
            {
                VignetteCriticalLoot? critical = FindCriticalLoot(faction, (uint)wave.loot);
                if (critical == null)
                {
                    return false;
                }
                part.kind = PART_CRITICAL_LOOT;
                part.critical_loot = critical;
                part.goal = wave.loot;
                part.loot.archID = critical.archetype;
                part.loot.count = 1;
                loot = part;
            }
            else
            {
                part.kind = PART_BONUS_LOOT;
                part.critical_loot = null;
                part.goal = 0;
                part.loot.archID = bonus.archetype;
                part.loot.count = (uint)(int)RandomRange(bonus.min_count, bonus.max_count);
                loot = part;
            }

            part.rel_pos = true;
            part.loot.system = @params.system;
            part.loot.hitPtsPercentage = (float)Globals.RandomFraction() * 0.7f + 0.3f;
            part.rel_offset = default;
        }

        int first_role = wave.target ? SHIP_ROLE_BIG : SHIP_ROLE_DEFENSIVE;
        return AddVignetteShips(group, faction, wave.choice, first_flags, flags, first_role, SHIP_ROLE_DEFENSIVE, loot, name,
            !friendly);
    }
}

internal static partial class VignetteStages_cpp
{
    internal static readonly ImmutableArray<string> SOLAR_PILOTS =
    [
        "pilot_rm_solar_easiest",
        "pilot_rm_solar_easy",
        "pilot_rm_solar_hard",
        "pilot_rm_solar_hardest",
    ];
    internal const float SOLAR_ATTITUDE = -0.9f;
    internal const float PRE_BATTLE_DISTANCE = 6000.0f;
    internal static readonly uint NODE_BRANCH = CreateID("branch");

    internal static VignetteWave EscortWave(VignetteWave wave)
    {
        VignetteWave escort = wave.Clone();
        if (wave.choice.count == 0)
        {
            if (wave.choice.rank == 0)
            {
                escort.choice.rank = 1;
            }
            escort.choice.count = 1;
        }
        return escort;
    }

    internal static bool AddVignetteShips(EncounterShipGroup group, uint faction, VignetteShipChoice choice, EncounterObjectFlags first_flags, EncounterObjectFlags flags, int first_role, int role, EncounterObjectPart? loot, NpcRepInfo? name, bool exact_rank)
    {
        if (choice.count == 0)
        {
            return false;
        }

        FactionProps? props = FindFactionProps(faction);
        if (props == null)
        {
            return false;
        }
        props.get_formation(SHIPCLASS_FIGHTERS, ref group.formation.id);
        Formation? formation = FindFormation(group.formation.id);
        if (formation == null)
        {
            return false;
        }
        int room = formation.positions.Count;

        VectorSet<uint> classes = new();
        classes.AddUnique(SHIPCLASS_CLASS_FIGHTER);

        string rank;
        if (choice.rank == 0)
        {
            rank = "D1";
        }
        else
        {
            rank = $"D{choice.rank}";
        }
        classes.AddUnique(CreateID(rank));

        NpcShipArch? arch = PickNpcShipArch(faction, classes, -1);
        if (arch == null)
        {
            return false;
        }
        if (exact_rank && (choice.rank == 0 || global::System.Math.Abs(arch.level - choice.rank) >= 2))
        {
            return false;
        }

        EncounterShipSpawn ship = new();
        ship.random_name = true;
        ship.npc.affiliation = faction;
        ship.npc.npc_ship_arch = arch.nickname;

        for (int i = 0; i < choice.count; i++)
        {
            if (room-- <= 0)
            {
                break;
            }

            if (i == 0)
            {
                if (loot != null)
                {
                    ship.parts.Add(loot.Clone());
                }
                ship.flags = first_flags;
                ship.role = first_role;
                if (first_role == SHIP_ROLE_BIG)
                {
                    ship.random_name = false;
                    ship.name = name;
                }
            }
            else
            {
                ship.parts.Clear();
                ship.flags = flags;
                ship.role = role;
                ship.random_name = true;
                ship.name = null;
            }

            string nickname = $"Vignette_ship_{ContentModule.Current.s_ship_count++:X}";
            ship.nickname = nickname;
            group.ships.Add(ship.Clone());
        }

        return true;
    }

    internal static void AddSolarGroups(VignetteParams @params, uint faction, float amount, SolarFormation formation, List<(KillableSolar? solar, float weight)> solars, bool kill_big, bool kill_defensive, List<EncounterSolarGroup> groups)
    {
        int count = formation.get_count();
        float total = 0.0f;

        foreach ((KillableSolar? solar, float weight) in solars)
        {
            float sum = 0.0f;

            EncounterObjectFlags flags = EncounterObjectFlags.None;
            if ((solar!.kind == 0 && kill_big) || (solar.kind == 1 && kill_defensive))
            {
                flags = EncounterObjectFlags.Target;
            }

            for (int i = 0; i < count; i++)
            {
                SolarFormationEntry? entry = formation.get_entry((uint)i);
                if ((uint)solar.kind == entry!.kind && (sum == 0.0f || total < amount))
                {
                    EncounterSolarGroup group = new();

                    string nickname = $"Vignette_solar_{ContentModule.Current.s_solar_count++:X}";
                    group.name = nickname;
                    group.faction = faction;
                    group.transform.Translation = @params.position + entry.xform.Translation;
                    group.transform.Orientation = entry.xform.Orientation;
                    group.archetype = solar.archetype;
                    group.loadout = solar.loadout;

                    float level = (weight - solar.min_difficulty) / (solar.max_difficulty - solar.min_difficulty);
                    if (level >= 0.999f)
                    {
                        level = 0.999f;
                    }
                    int pilot_index = FloatToInt(solar.pilot_choices * level);
                    if (pilot_index < 0)
                    {
                        pilot_index = 0;
                    }
                    else if (pilot_index > 3)
                    {
                        pilot_index = 3;
                    }
                    uint pilot = CreateID(SOLAR_PILOTS[pilot_index]);
                    LoadPilotPersonality(pilot, group.personality);
                    group.has_pilot = true;
                    group.attitude = SOLAR_ATTITUDE;
                    group.system = @params.system;
                    group.flags = flags;
                    group.hit_points = FloatToInt((solar.max_hit_points - solar.min_hit_points) * level +
                        solar.min_hit_points);
                    group.kind = solar.kind;
                    group.solar = solar;
                    sum += weight;
                    groups.Add(group);
                }

                if (sum + total >= amount)
                {
                    break;
                }
            }

            total += sum;
        }
    }

    internal static int CriticalLootGoal(bool bring_back, bool tractor_in, bool destroy)
    {
        if (bring_back)
        {
            return LOOT_GOAL_RETURN;
        }
        if (tractor_in)
        {
            return LOOT_GOAL_TRACTOR;
        }
        return destroy ? LOOT_GOAL_DESTROY : 0;
    }
}

public sealed partial class ContentModule
{
    internal int s_ship_count = 0;
    internal int s_solar_count = 0;
}
