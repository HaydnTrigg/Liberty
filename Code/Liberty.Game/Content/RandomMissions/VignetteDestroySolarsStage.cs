using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Game.Content.Encounters;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteDestroySolarsStage : VignetteStage
{
    public VignetteDestroySolarsStage()
    {
        Clear();
    }

    public VignetteDestroySolarsStage(VignetteStage stage)
    {
        CopyFrom(stage);
        Clear();
    }

    public override bool Decided()
    {
        return Cavalry;
    }

    public bool BigSolar;

    public bool PkBigSolar;

    public bool DefensiveSolars;

    public bool PkDefensiveSolars;

    public bool Cavalry;

    public bool PkHostileShips;

    public bool HostileShipsAtInstallation;

    public bool HostileShipsAfter30S;

    public bool HostileWaves;

    public bool FriendlyShipsAtInstallation;

    public bool FriendlyShipsAfter30S;

    public void Clear()
    {
        BigSolar = false;
        PkBigSolar = false;
        DefensiveSolars = false;
        PkDefensiveSolars = false;
        Cavalry = false;
        PkHostileShips = false;
        HostileShipsAtInstallation = false;
        HostileShipsAfter30S = false;
        HostileWaves = false;
        FriendlyShipsAtInstallation = false;
        FriendlyShipsAfter30S = false;
    }

    private static readonly ImmutableArray<(uint id, global::System.Action<VignetteDestroySolarsStage>? set)> s_decisions =
    [
        new(NicknameId.Create("big_solar"), stage => stage.BigSolar = true),
        new(NicknameId.Create("pk_big_solar"), stage => stage.PkBigSolar = true),
        new(NicknameId.Create("defensive_solars"), stage => stage.DefensiveSolars = true),
        new(NicknameId.Create("pk_defensive_solars"), stage => stage.PkDefensiveSolars = true),
        new(NicknameId.Create("cavalry"), stage => stage.Cavalry = true),
        new(NicknameId.Create("hostile_ships"), null),
        new(NicknameId.Create("pk_hostile_ships"), stage => stage.PkHostileShips = true),
        new(NicknameId.Create("hostile_ships_at_installation"), stage => stage.HostileShipsAtInstallation = true),
        new(NicknameId.Create("hostile_ships_after_30_s"), stage => stage.HostileShipsAfter30S = true),
        new(NicknameId.Create("hostile_waves"), stage => stage.HostileWaves = true),
        new(NicknameId.Create("friendly_ships"), null),
        new(NicknameId.Create("friendly_ships_at_installation"), stage => stage.FriendlyShipsAtInstallation = true),
        new(NicknameId.Create("friendly_ships_after_30_s"), stage => stage.FriendlyShipsAfter30S = true),
        new(NicknameId.Create("friendly_waves"), null),
    ];

    public override bool Select(VignetteNode node, bool takesFirstChild)
    {
        if (!takesFirstChild)
        {
            return false;
        }

        foreach ((uint id, global::System.Action<VignetteDestroySolarsStage>? set) in s_decisions)
        {
            if (node.Nickname.Id == id)
            {
                set?.Invoke(this);
                return true;
            }
        }
        return node.Nickname.Id == VignetteStage.s_branchNodeId;
    }

    public override VignetteStage Next()
    {
        if (Cavalry)
        {
            return new VignetteCavalryStage();
        }
        throw new InvalidOperationException("No stage follows.");
    }

    public override bool Create(VignetteParameters parameters, CountedReference<EncounterDescription> description)
    {
        CountedReference<BattleEncounterDescription> battle = new(new BattleEncounterDescription(EncounterKind.DestroySolars));
        ((IReferenceCounted)battle.Required).Release();
        battle.Required.Spawner.Active = true;
        battle.Required.MissionType = MissionKind.DestroyInstallation;

        bool succeeded = CreateSolars(parameters, battle.Required.MainSolars);

        Vector position = parameters.Position;
        BattleShipSpawner spawner = battle.Required.MainBattle;
        spawner.Position = position;

        float waves = ((HostileShipsAtInstallation ? 1 : 0) + (HostileShipsAfter30S ? 1 : 0)) + (HostileWaves ? 1 : 0) * 0.5f;
        float difficulty = 0.6f / (1.0f < waves ? waves : 1.0f) * parameters.Difficulty;
        float half = difficulty * 0.5f;

        if (HostileShipsAtInstallation)
        {
            VignetteWave wave = new();
            wave.Required = PkHostileShips;
            wave.MustKill = PkHostileShips;
            VignetteTables.PickShipChoice(wave.Choice, difficulty, parameters.EnemyGroup);
            succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, wave, position, false, null);
        }

        if (FriendlyShipsAtInstallation)
        {
            VignetteWave wave = new();
            wave.SpawnKind = ShipGroupSpawnKind.AfterStart;
            wave.SpawnValue = 1;
            VignetteTables.PickShipChoice(wave.Choice, half, parameters.OfferGroup);
            succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, VignetteStage.EscortWave(wave), position, true, null);
        }

        if (HostileShipsAfter30S)
        {
            VignetteWave wave = new();
            wave.Required = PkHostileShips;
            wave.MustKill = PkHostileShips;
            if (HostileShipsAtInstallation)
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
            VignetteWave wave = new();
            wave.SpawnKind = ShipGroupSpawnKind.AfterStart;
            wave.SpawnValue = 9;
            VignetteTables.PickShipChoice(wave.Choice, half, parameters.OfferGroup);
            succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, VignetteStage.EscortWave(wave), position, true, null);
        }

        if (HostileWaves)
        {
            VignetteWave wave = new();
            wave.MustKill = PkHostileShips;
            if ((HostileShipsAtInstallation || HostileShipsAfter30S) && GameRandom.Next(2) != 0)
            {
                wave.SpawnKind = ShipGroupSpawnKind.ShipsLeft;
                wave.SpawnValue = 1;
            }
            else
            {
                wave.SpawnKind = ShipGroupSpawnKind.AfterStart;
                wave.SpawnValue = 240;
            }
            VignetteTables.PickShipChoice(wave.Choice, difficulty, parameters.EnemyGroup);
            succeeded &= VignetteStage.CreateVignetteWave(parameters, spawner, wave, position, false, null);
        }

        description.CopyFrom(battle);
        battle.Release();
        return succeeded;
    }

    public bool CreateSolars(VignetteParameters parameters, MainBattleSolarSpawner spawner)
    {
        spawner.Position = parameters.Position;
        spawner.Active = true;

        VectorSet<SolarKind> kinds = new();
        if (BigSolar)
        {
            kinds.AddUnique(SolarKind.Big);
        }
        if (DefensiveSolars)
        {
            kinds.AddUnique(SolarKind.Defensive);
        }

        SolarFormation? formation = VignetteTables.PickSolarFormation(kinds);
        if (formation == null)
        {
            return false;
        }

        ZoneProperties zone = ZoneProperties.None;
        StarSystems.GetNestedProperties(parameters.System, parameters.Position, ref zone);

        List<(KillableSolar solar, float weight)> solars = new();
        foreach (SolarKind kind in kinds)
        {
            float difficulty = parameters.Difficulty;
            switch (kind)
            {
                case SolarKind.Big:
                    if (HostileShipsAtInstallation)
                    {
                        difficulty *= 0.4f;
                    }
                    if (DefensiveSolars)
                    {
                        difficulty *= 0.6f;
                    }
                    break;
                case SolarKind.Defensive:
                    if (HostileShipsAtInstallation)
                    {
                        difficulty *= 0.4f;
                    }
                    if (BigSolar)
                    {
                        difficulty *= 1.0f - 0.6f;
                    }
                    break;
            }

            KillableSolar? solar = KillableSolar.Pick(parameters.EnemyGroup, kind, zone, difficulty);
            if (solar == null)
            {
                return false;
            }
            solars.Add((solar, difficulty));
        }

        VignetteStage.AddSolarGroups(parameters, parameters.EnemyGroup, parameters.Difficulty, formation, solars, PkBigSolar, PkDefensiveSolars,
            spawner.Groups);
        return true;
    }
}
