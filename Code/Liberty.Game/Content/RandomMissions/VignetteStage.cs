using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Game.Content.Encounters;
using Liberty.Game.Content.Personalities;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteStage
{
    public VignetteStage()
    {
        DestroySolars = false;
        Assassinate = false;
        DestroyShips = false;
        LootItem = false;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public bool DestroySolars;

    public bool Assassinate;

    public bool DestroyShips;

    public bool LootItem;

    public void CopyFrom(VignetteStage other)
    {
        DestroySolars = other.DestroySolars;
        Assassinate = other.Assassinate;
        DestroyShips = other.DestroyShips;
        LootItem = other.LootItem;
    }

    public virtual bool Decided()
    {
        return DestroySolars || Assassinate || DestroyShips || LootItem;
    }

    private static readonly uint s_idRandomMission = NicknameId.Create("random_mission");
    private static readonly uint s_idDestroySolars = NicknameId.Create("destroy_solars_mission");
    private static readonly uint s_idAssassinate = NicknameId.Create("assassinate_mission");
    private static readonly uint s_idDestroyShips = NicknameId.Create("destroy_ships_mission");
    private static readonly uint s_idLootItem = NicknameId.Create("loot_item_mission");

    public virtual bool Select(VignetteNode node, bool takesFirstChild)
    {
        if (!takesFirstChild)
        {
            return false;
        }

        uint id = node.Nickname.Id;
        if (id == s_idRandomMission)
        {
        }
        else if (id == s_idDestroySolars)
        {
            DestroySolars = true;
        }
        else if (id == s_idAssassinate)
        {
            Assassinate = true;
        }
        else if (id == s_idDestroyShips)
        {
            DestroyShips = true;
        }
        else if (id == s_idLootItem)
        {
            LootItem = true;
        }
        else
        {
            return false;
        }
        return true;
    }

    public virtual VignetteStage? Next()
    {
        if (DestroySolars)
        {
            return new VignetteDestroySolarsStage(this);
        }
        if (Assassinate)
        {
            return new VignetteAssassinateStage(this);
        }
        if (DestroyShips || LootItem)
        {
            return new VignetteFinalStage();
        }
        return null;
    }

    public virtual bool Create(VignetteParameters parameters, CountedReference<EncounterDescription> description)
    {
        description.Release();
        return false;
    }

    public static bool CreateVignetteWave(VignetteParameters parameters, BattleShipSpawner spawner, VignetteWave wave, in Vector position, bool friendly, NpcReputationInfo? targetName)
    {
        spawner.Active = true;

        uint faction = friendly ? parameters.OfferGroup : parameters.EnemyGroup;

        EncounterShipGroup group = new();
        spawner.Groups.Add(group);
        group.Required = wave.Required;
        group.EndsShipObjectives = wave.EndsShipObjectives;
        group.SpawnKind = wave.SpawnKind;
        group.SpawnValue = wave.SpawnValue;
        group.Transform.Translation = position;
        group.Attitude = friendly ? 0.9f : -0.9f;
        group.System = SystemInfo.Get(parameters.System);

        EncounterObjectFlags firstFlags = EncounterObjectFlags.None;
        EncounterObjectFlags flags = EncounterObjectFlags.None;
        if (wave.MustKill)
        {
            firstFlags = EncounterObjectFlags.Target;
            flags = EncounterObjectFlags.Target;
        }
        if (wave.Target)
        {
            firstFlags = EncounterObjectFlags.Target;
            flags = EncounterObjectFlags.None;
        }

        BonusLoot? bonus = null;
        if (!wave.CriticalLoot && GameRandom.Fraction() < BonusLoot.GetChance())
        {
            bonus = BonusLoot.Pick(parameters.EnemyGroup, parameters.Difficulty);
        }

        EncounterObjectPart part = new();
        EncounterObjectPart? loot = null;
        if (wave.CriticalLoot || bonus != null)
        {
            part.Loot.CanAiTractor = false;
            if (wave.CriticalLoot)
            {
                VignetteCriticalLoot? critical = CriticalLoot.Find(faction, (uint)wave.CriticalLootGoal);
                if (critical == null)
                {
                    return false;
                }
                part.Kind = EncounterPartKind.CriticalLoot;
                part.CriticalLoot = critical;
                part.Goal = wave.CriticalLootGoal;
                part.Loot.ArchetypeId = critical.Archetype;
                part.Loot.Count = 1;
                loot = part;
            }
            else
            {
                part.Kind = EncounterPartKind.BonusLoot;
                part.CriticalLoot = null;
                part.Goal = 0;
                part.Loot.ArchetypeId = bonus.Archetype;
                part.Loot.Count = (uint)(int)GameRandom.Range(bonus.MinCount, bonus.MaxCount);
                loot = part;
            }

            part.RelativePosition = true;
            part.Loot.System = parameters.System;
            part.Loot.HitPointsFraction = (float)GameRandom.Fraction() * 0.7f + 0.3f;
            part.RelativeOffset = default;
        }

        int firstRole = wave.Target ? EncounterShipRole.Big : EncounterShipRole.Defensive;
        return AddVignetteShips(group, faction, wave.Choice, firstFlags, flags, firstRole, EncounterShipRole.Defensive, loot, targetName,
            !friendly);
    }

    internal static readonly ImmutableArray<string> s_solarPilots =
    [
        "pilot_rm_solar_easiest",
        "pilot_rm_solar_easy",
        "pilot_rm_solar_hard",
        "pilot_rm_solar_hardest",
    ];

    internal const float SolarAttitude = -0.9f;

    internal const float PreBattleDistance = 6000.0f;

    internal static readonly uint s_branchNodeId = NicknameId.Create("branch");

    internal static VignetteWave EscortWave(VignetteWave wave)
    {
        VignetteWave escort = wave.Clone();
        if (wave.Choice.Count == 0)
        {
            if (wave.Choice.Rank == 0)
            {
                escort.Choice.Rank = 1;
            }
            escort.Choice.Count = 1;
        }
        return escort;
    }

    internal static bool AddVignetteShips(EncounterShipGroup group, uint faction, VignetteShipChoice choice, EncounterObjectFlags firstFlags, EncounterObjectFlags flags, int firstRole, int role, EncounterObjectPart? loot, NpcReputationInfo? targetName, bool exactRank)
    {
        if (choice.Count == 0)
        {
            return false;
        }

        FactionProperties? properties = FactionProperties.Find(faction);
        if (properties == null)
        {
            return false;
        }
        properties.GetFormation(ShipClasses.Fighters, ref group.Formation.Id);
        Formation? formation = Formation.Find(group.Formation.Id);
        if (formation == null)
        {
            return false;
        }
        int room = formation.Positions.Count;

        VectorSet<uint> classes = new();
        classes.AddUnique(ShipClasses.ClassFighter);

        string rank;
        if (choice.Rank == 0)
        {
            rank = "D1";
        }
        else
        {
            rank = $"D{choice.Rank}";
        }
        classes.AddUnique(NicknameId.Create(rank));

        NpcShipArchetype? archetype = Factions.PickNpcShipArchetype(faction, classes, -1);
        if (archetype == null)
        {
            return false;
        }
        if (exactRank && (choice.Rank == 0 || global::System.Math.Abs(archetype.Level - choice.Rank) >= 2))
        {
            return false;
        }

        EncounterShipSpawn ship = new();
        ship.RandomName = true;
        ship.Npc.Affiliation = faction;
        ship.Npc.NpcShipArchetype = archetype.Nickname;

        for (int choiceIndex = 0; choiceIndex < choice.Count; choiceIndex++)
        {
            if (room-- <= 0)
            {
                break;
            }

            if (choiceIndex == 0)
            {
                if (loot != null)
                {
                    ship.Parts.Add(loot.Clone());
                }
                ship.Flags = firstFlags;
                ship.Role = firstRole;
                if (firstRole == EncounterShipRole.Big)
                {
                    ship.RandomName = false;
                    ship.Name = targetName;
                }
            }
            else
            {
                ship.Parts.Clear();
                ship.Flags = flags;
                ship.Role = role;
                ship.RandomName = true;
                ship.Name = null;
            }

            string nickname = $"Vignette_ship_{ContentModule.Current._vignetteShipCount++:X}";
            ship.Nickname = nickname;
            group.Ships.Add(ship.Clone());
        }

        return true;
    }

    internal static void AddSolarGroups(VignetteParameters parameters, uint faction, float amount, SolarFormation formation, List<(KillableSolar? solar, float weight)> solars, bool killBig, bool killDefensive, List<EncounterSolarGroup> groups)
    {
        int count = formation.GetCount();
        float total = 0.0f;

        foreach ((KillableSolar? solar, float weight) in solars)
        {
            float sum = 0.0f;

            EncounterObjectFlags flags = EncounterObjectFlags.None;
            if ((solar!.Kind == 0 && killBig) || (solar.Kind == 1 && killDefensive))
            {
                flags = EncounterObjectFlags.Target;
            }

            for (int entryIndex = 0; entryIndex < count; entryIndex++)
            {
                SolarFormationEntry? entry = formation.GetEntry((uint)entryIndex);
                if ((uint)solar.Kind == entry!.Kind && (sum == 0.0f || total < amount))
                {
                    EncounterSolarGroup group = new();

                    string nickname = $"Vignette_solar_{ContentModule.Current._vignetteSolarCount++:X}";
                    group.Name = nickname;
                    group.Faction = faction;
                    group.Transform.Translation = parameters.Position + entry.Transform.Translation;
                    group.Transform.Orientation = entry.Transform.Orientation;
                    group.Archetype = solar.Archetype;
                    group.Loadout = solar.Loadout;

                    float level = (weight - solar.MinDifficulty) / (solar.MaxDifficulty - solar.MinDifficulty);
                    if (level >= 0.999f)
                    {
                        level = 0.999f;
                    }
                    int pilotIndex = FloatToInt(solar.PilotChoices * level);
                    if (pilotIndex < 0)
                    {
                        pilotIndex = 0;
                    }
                    else if (pilotIndex > 3)
                    {
                        pilotIndex = 3;
                    }
                    uint pilot = NicknameId.Create(s_solarPilots[pilotIndex]);
                    Pilots.LoadPersonality(pilot, group.Personality);
                    group.HasPilot = true;
                    group.Attitude = SolarAttitude;
                    group.System = parameters.System;
                    group.Flags = flags;
                    group.HitPoints = FloatToInt((solar.MaxHitPoints - solar.MinHitPoints) * level +
                        solar.MinHitPoints);
                    group.Kind = solar.Kind;
                    group.Solar = solar;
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

    internal static int CriticalLootGoal(bool bringBack, bool tractorIn, bool destroy)
    {
        if (bringBack)
        {
            return LootGoal.Return;
        }
        if (tractorIn)
        {
            return LootGoal.Tractor;
        }
        return destroy ? LootGoal.Destroy : 0;
    }
}
