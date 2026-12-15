using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Game.Content.Encounters;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteAssassinateStage : VignetteStage
{
    public VignetteAssassinateStage(VignetteStage stage)
    {
        CopyFrom(stage);
        Clear();
    }

    public override bool Decided()
    {
        return false;
    }

    public override VignetteStage Next()
    {
        throw new InvalidOperationException("No stage follows.");
    }

    public bool AssassinateShip;

    public bool TargetDropsCriticalLoot;

    public bool BringBackLoot;

    public bool TractorInLoot;

    public bool DestroyLoot;

    public bool PreBattle;

    public bool TargetSpawnsAtPreBattle;

    public bool PreBattleNonTargetWave;

    public bool PreBattleWaveRuns;

    public bool DefensiveSolarsAtMainBattle;

    public bool TargetSpawnsAtMainBattle;

    public bool MainBattleNonTargetWave;

    public bool WaveJustAfterMainBattleStarts;

    public bool ContinuousReenforcements;

    public bool PkAllShips;

    public bool PreBattleWave2;

    public bool MainBattleWave1;

    public bool MainBattleWave2;

    public bool FriendlyShipsAtMainBattle;

    public bool FriendlyShipsAfter30S;

    public bool FriendlyShipsComeInToWhoopUp;

    public void Clear()
    {
        AssassinateShip = false;
        TargetDropsCriticalLoot = false;
        BringBackLoot = false;
        TractorInLoot = false;
        DestroyLoot = false;
        PreBattle = false;
        TargetSpawnsAtPreBattle = false;
        PreBattleNonTargetWave = false;
        PreBattleWaveRuns = false;
        DefensiveSolarsAtMainBattle = false;
        TargetSpawnsAtMainBattle = false;
        MainBattleNonTargetWave = false;
        WaveJustAfterMainBattleStarts = false;
        ContinuousReenforcements = false;
        PkAllShips = false;
        PreBattleWave2 = false;
        MainBattleWave1 = false;
        MainBattleWave2 = false;
        FriendlyShipsAtMainBattle = false;
        FriendlyShipsAfter30S = false;
        FriendlyShipsComeInToWhoopUp = false;
    }

    private static readonly ImmutableArray<(uint id, global::System.Action<VignetteAssassinateStage>? set)> s_decisions =
    [
        new(NicknameId.Create("assassinate_ship"), stage => stage.AssassinateShip = true),
        new(NicknameId.Create("assassinate_solar"), null),
        new(NicknameId.Create("target_drops_critical_loot"), stage => stage.TargetDropsCriticalLoot = true),
        new(NicknameId.Create("bring_back_loot"), stage => stage.BringBackLoot = true),
        new(NicknameId.Create("tractor_in_loot"), stage => stage.TractorInLoot = true),
        new(NicknameId.Create("destroy_loot"), stage => stage.DestroyLoot = true),
        new(NicknameId.Create("target_spawns_with_wave"), null),
        new(NicknameId.Create("pre_battle"), stage => stage.PreBattle = true),
        new(NicknameId.Create("target_spawns_at_pre_battle"), stage => stage.TargetSpawnsAtPreBattle = true),
        new(NicknameId.Create("pre_battle_non_target_wave"), stage => stage.PreBattleNonTargetWave = true),
        new(NicknameId.Create("pre_battle_wave_runs"), stage => stage.PreBattleWaveRuns = true),
        new(NicknameId.Create("pk_pre_battle_wave"), null),
        new(NicknameId.Create("target_runs_to_main_battle"), null),
        new(NicknameId.Create("main_battle"), null),
        new(NicknameId.Create("defensive_solars_at_main_battle"), stage => stage.DefensiveSolarsAtMainBattle = true),
        new(NicknameId.Create("target_spawns_at_main_battle"), stage => stage.TargetSpawnsAtMainBattle = true),
        new(NicknameId.Create("main_battle_non_target_wave"), stage => stage.MainBattleNonTargetWave = true),
        new(NicknameId.Create("wave_just_after_main_battle_starts"),
            stage => stage.WaveJustAfterMainBattleStarts = true),
        new(NicknameId.Create("continuous_reenforcements"), stage => stage.ContinuousReenforcements = true),
        new(NicknameId.Create("pk_all_ships"), stage => stage.PkAllShips = true),
        new(NicknameId.Create("pre_battle_wave_1"), null),
        new(NicknameId.Create("pre_battle_wave_2"), stage => stage.PreBattleWave2 = true),
        new(NicknameId.Create("main_battle_wave_1"), stage => stage.MainBattleWave1 = true),
        new(NicknameId.Create("main_battle_wave_2"), stage => stage.MainBattleWave2 = true),
        new(NicknameId.Create("friendly_ships_at_main_battle"), stage => stage.FriendlyShipsAtMainBattle = true),
        new(NicknameId.Create("friendly_ships_after_30_s"), stage => stage.FriendlyShipsAfter30S = true),
        new(NicknameId.Create("friendly_ships_come_in_to_whoop_up"),
            stage => stage.FriendlyShipsComeInToWhoopUp = true),
    ];

    public override bool Select(VignetteNode node, bool takesFirstChild)
    {
        if (!takesFirstChild)
        {
            return false;
        }

        foreach ((uint id, global::System.Action<VignetteAssassinateStage>? set) in s_decisions)
        {
            if (node.Nickname.Id == id)
            {
                set?.Invoke(this);
                return true;
            }
        }
        return node.Nickname.Id == VignetteStage.s_branchNodeId;
    }

    public override bool Create(VignetteParameters parameters, CountedReference<EncounterDescription> description)
    {
        CountedReference<BattleEncounterDescription> battle = new(new BattleEncounterDescription(AssassinateShip ? EncounterKind.AssassinateShip : EncounterKind.AssassinateSolar));
        ((IReferenceCounted)battle.Required).Release();
        battle.Required.Spawner.Active = true;

        if (AssassinateShip)
        {
            if (BringBackLoot)
            {
                battle.Required.MissionType = MissionKind.CapturePrisoner;
            }
            else if (TractorInLoot)
            {
                battle.Required.MissionType = MissionKind.TractorLoot;
            }
            else if (DestroyLoot)
            {
                battle.Required.MissionType = MissionKind.DestroyContraband;
            }
            else
            {
                battle.Required.MissionType = MissionKind.Assassinate;
            }
        }
        else
        {
            battle.Required.MissionType = MissionKind.KillShips;
        }

        VignetteParameters parametersCopy = parameters.Clone();
        if (TargetDropsCriticalLoot && BringBackLoot)
        {
            parametersCopy.Difficulty *= 0.9f;
        }

        if (AssassinateShip)
        {
            FactionNames? names = FactionNames.Find(parametersCopy.EnemyGroup);
            if (names == null || names.MaleNames.Empty())
            {
                battle.Release();
                return false;
            }
            battle.Required.Npc.Gender = Gender.Male;
            if (!NpcNames.Create(parametersCopy.EnemyGroup, new NpcNameInfo(), battle.Required.Npc, true))
            {
                battle.Release();
                return false;
            }
        }

        int preWaves = 0;
        if (PreBattle)
        {
            if (PkAllShips)
            {
                preWaves = (PreBattleWave2 ? 1 : 0) + 1;
            }
            else
            {
                preWaves = (PreBattleNonTargetWave ? 1 : 0) + (TargetSpawnsAtPreBattle ? 1 : 0);
            }
        }

        int mainWaves;
        if (PkAllShips)
        {
            mainWaves = (ContinuousReenforcements ? 1 : 0) + (MainBattleWave2 ? 1 : 0) * 2;
        }
        else
        {
            mainWaves = (ContinuousReenforcements ? 1 : 0) + (WaveJustAfterMainBattleStarts ? 1 : 0) +
                (MainBattleNonTargetWave ? 1 : 0) + (TargetSpawnsAtMainBattle ? 1 : 0);
        }

        int waves = preWaves + mainWaves;
        float difficulty = 0.0f;
        if (waves != 0)
        {
            difficulty = parametersCopy.Difficulty / ((waves + 1.0f) * 0.5f);
        }

        bool succeeded = true;
        if (PreBattle)
        {
            succeeded &= CreatePreBattle(parametersCopy, battle.Required.PreBattle, difficulty, battle.Required.Npc);
        }
        succeeded &= CreateMainBattle(parametersCopy, battle.Required.MainBattle, difficulty, battle.Required.MainSolars, battle.Required.Npc);

        description.CopyFrom(battle);
        battle.Release();
        return succeeded;
    }

    public bool AddDefensiveSolars(VignetteParameters parameters, MainBattleSolarSpawner spawner)
    {
        int count = GameRandom.Next(1, 4);

        spawner.Active = true;
        spawner.Position = parameters.Position;

        VectorSet<SolarKind> kinds = new();
        kinds.AddUnique(SolarKind.Defensive);

        SolarFormation? formation = VignetteTables.PickSolarFormation(kinds);
        if (formation == null)
        {
            return false;
        }

        ZoneProperties zone = ZoneProperties.None;
        StarSystems.GetNestedProperties(parameters.System, parameters.Position, ref zone);

        float amount = parameters.Difficulty * 0.25f;
        float weight = amount / count;
        KillableSolar? solar = KillableSolar.Pick(parameters.EnemyGroup, SolarKind.Defensive, zone, weight);
        if (solar == null)
        {
            return false;
        }

        List<(KillableSolar solar, float weight)> solars = new();
        solars.Add((solar, weight));
        VignetteStage.AddSolarGroups(parameters, parameters.EnemyGroup, amount, formation, solars, false, false, spawner.Groups);
        return true;
    }

    public bool CreatePreBattle(VignetteParameters parameters, PreBattleSpawner spawner, float difficulty, NpcReputationInfo? targetName)
    {
        bool succeeded = true;
        PreBattleEnd endKind = PreBattleEnd.None;
        int endValue = -1;
        Vector position = parameters.Position +
            RandomPoints.InsideRing(VignetteStage.PreBattleDistance, VignetteStage.PreBattleDistance - 500.0f, 300.0f);

        spawner.Position = position;

        if (PkAllShips)
        {
            if (PreBattleWaveRuns)
            {
                endKind = PreBattleEnd.ShipCount;
                endValue = 1;
            }

            VignetteWave wave = new(true, false, true, false, false);
            VignetteTables.PickShipChoice(wave.Choice, difficulty, parameters.EnemyGroup);
            succeeded = VignetteStage.CreateVignetteWave(parameters, spawner, wave, position, false, null);

            if (PreBattleWave2)
            {
                wave.SpawnKind = ShipGroupSpawnKind.ShipsLeft;
                wave.SpawnValue = 1;
                VignetteTables.PickShipChoice(wave.Choice, difficulty, parameters.EnemyGroup);
                succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, wave, position, false, null);
            }
        }
        else
        {
            if (PreBattleNonTargetWave)
            {
                VignetteWave wave = new(true, false, true, false, false);
                if (!TargetSpawnsAtPreBattle)
                {
                    if (PreBattleWaveRuns)
                    {
                        endKind = PreBattleEnd.ShipCount;
                        endValue = 1;
                    }
                    else
                    {
                        endKind = PreBattleEnd.None;
                    }
                }
                VignetteTables.PickShipChoice(wave.Choice, difficulty, parameters.EnemyGroup);
                succeeded = VignetteStage.CreateVignetteWave(parameters, spawner, wave, position, false, null);
            }

            if (TargetSpawnsAtPreBattle)
            {
                VignetteWave wave = new(true, true, false, true, TargetDropsCriticalLoot);
                if (TargetDropsCriticalLoot)
                {
                    wave.CriticalLootGoal = VignetteStage.CriticalLootGoal(BringBackLoot, TractorInLoot, DestroyLoot);
                }

                if (PreBattleNonTargetWave)
                {
                    if (spawner.Groups[^1].Ships.Count > 1)
                    {
                        wave.SpawnKind = ShipGroupSpawnKind.ShipsLeft;
                        wave.SpawnValue = 1;
                    }
                    else
                    {
                        wave.SpawnKind = ShipGroupSpawnKind.AfterPrevious;
                        wave.SpawnValue = 8;
                    }
                }
                else
                {
                    wave.SpawnKind = ShipGroupSpawnKind.WithPrevious;
                }

                endKind = PreBattleEnd.BigShipHealth;
                endValue = 99;
                VignetteTables.PickShipChoice(wave.Choice, difficulty * 1.5f, parameters.EnemyGroup);
                succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, wave, position, false, targetName);
            }
        }

        spawner.EndKind = endKind;
        spawner.EndValue = endValue;
        return succeeded;
    }

    public bool CreateMainBattle(VignetteParameters parameters, BattleShipSpawner spawner, float difficulty, MainBattleSolarSpawner solars, NpcReputationInfo? targetName)
    {
        bool succeeded = true;
        Vector position = parameters.Position;

        if (DefensiveSolarsAtMainBattle)
        {
            succeeded = AddDefensiveSolars(parameters, solars);
        }

        float half = difficulty * 0.5f;
        spawner.Position = parameters.Position;

        if (PkAllShips)
        {
            VignetteWave wave = new(true, false, true, false, false);
            VignetteWave escort = new(false, false, false, false, false);
            escort.SpawnKind = ShipGroupSpawnKind.AfterPrevious;
            escort.SpawnValue = 1;

            if (MainBattleWave1)
            {
                VignetteTables.PickShipChoice(wave.Choice, difficulty, parameters.EnemyGroup);
                succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, wave, position, false, null);
            }

            if (FriendlyShipsAtMainBattle)
            {
                VignetteTables.PickShipChoice(escort.Choice, half, parameters.OfferGroup);
                succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, VignetteStage.EscortWave(escort), position, true, null);
            }

            if (MainBattleWave2)
            {
                if (MainBattleWave1)
                {
                    wave.SpawnKind = ShipGroupSpawnKind.ShipsLeft;
                    wave.SpawnValue = 1;
                }
                else
                {
                    wave.SpawnKind = ShipGroupSpawnKind.AfterStart;
                    wave.SpawnValue = 8;
                }
                VignetteTables.PickShipChoice(wave.Choice, difficulty, parameters.EnemyGroup);
                succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, wave, position, false, null);
            }

            if (FriendlyShipsAfter30S)
            {
                escort.SpawnKind = ShipGroupSpawnKind.AfterStart;
                escort.SpawnValue = 60;
                VignetteTables.PickShipChoice(escort.Choice, half, parameters.OfferGroup);
                succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, VignetteStage.EscortWave(escort), position, true, null);
            }

            if (ContinuousReenforcements)
            {
                wave.Required = false;
                wave.MustKill = true;
                wave.SpawnKind = ShipGroupSpawnKind.AfterPrevious;
                wave.SpawnValue = 240;
                VignetteTables.PickShipChoice(wave.Choice, difficulty, parameters.EnemyGroup);
                succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, wave, position, false, null);
                return succeeded;
            }

            if (FriendlyShipsComeInToWhoopUp)
            {
                escort.SpawnKind = ShipGroupSpawnKind.AfterPrevious;
                escort.SpawnValue = 9;
                VignetteTables.PickShipChoice(escort.Choice, half, parameters.OfferGroup);
                succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, VignetteStage.EscortWave(escort), position, true, null);
                escort.SpawnValue = 25;
                succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, VignetteStage.EscortWave(escort), position, true, null);
                succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, VignetteStage.EscortWave(escort), position, true, null);
            }
            return succeeded;
        }

        if (MainBattleNonTargetWave)
        {
            VignetteWave wave = new();
            wave.Required = TargetSpawnsAtMainBattle;
            wave.MustKill = TargetSpawnsAtMainBattle;
            VignetteTables.PickShipChoice(wave.Choice, difficulty, parameters.EnemyGroup);
            succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, wave, position, false, null);
        }

        if (TargetSpawnsAtMainBattle)
        {
            VignetteWave wave = new(true, true, false, true, false);
            if (MainBattleNonTargetWave)
            {
                wave.SpawnKind = ShipGroupSpawnKind.AfterPrevious;
                wave.SpawnValue = 45;
            }
            else
            {
                wave.SpawnKind = ShipGroupSpawnKind.WithPrevious;
            }

            wave.CriticalLoot = TargetDropsCriticalLoot;
            if (TargetDropsCriticalLoot)
            {
                wave.CriticalLootGoal = VignetteStage.CriticalLootGoal(BringBackLoot, TractorInLoot, DestroyLoot);
            }

            float targetDifficulty = difficulty * 1.5f;
            if (!MainBattleNonTargetWave)
            {
                targetDifficulty = targetDifficulty * 1.3f;
            }
            VignetteTables.PickShipChoice(wave.Choice, targetDifficulty, parameters.EnemyGroup);
            succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, wave, position, false, targetName);
        }

        if (WaveJustAfterMainBattleStarts)
        {
            VignetteWave wave = new();
            wave.SpawnKind = ShipGroupSpawnKind.AfterPrevious;
            wave.SpawnValue = 240;
            VignetteTables.PickShipChoice(wave.Choice, difficulty, parameters.EnemyGroup);
            succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, wave, position, false, null);
        }

        if (ContinuousReenforcements)
        {
            VignetteWave wave = new();
            wave.SpawnKind = ShipGroupSpawnKind.AfterPrevious;
            wave.SpawnValue = 120;
            VignetteTables.PickShipChoice(wave.Choice, difficulty, parameters.EnemyGroup);
            succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, wave, position, false, null);
        }

        return succeeded;
    }
}
