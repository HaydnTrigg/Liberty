using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Game.Content.Comms;
using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Encounters;

public class Encounter
{
    public SystemId System;
    public uint Zone;
    public float Period;
    public float LastUpdateTime;
    public int Difficulty;
    public WeightedVector<List<EncounterFormationReference>> Permutations = new();
    public int Permutation = -1;
    public List<EncounterFormation> Formations = new();
    public WeightedVector<ReputationGroupId> Factions = new();

    protected virtual void Destruct()
    {
        foreach (EncounterFormation formation in Formations)
        {
            formation.Delete();
        }
    }

    public void Delete() => Destruct();

    public Encounter Clone()
    {
        Encounter copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(Encounter other)
    {
        if (ReferenceEquals(this, other))
        {
            return;
        }
        System = other.System;
        Zone = other.Zone;
        Period = other.Period;
        LastUpdateTime = other.LastUpdateTime;
        Difficulty = other.Difficulty;
        Permutations.Clear();
        foreach ((List<EncounterFormationReference> formations, float weight) in other.Permutations)
        {
            Permutations.Add((new List<EncounterFormationReference>(formations), weight));
        }
        Permutation = other.Permutation;
        Formations.Clear();
        Formations.AddRange(other.Formations.ConvertAll(formation => formation.Clone()));
        Factions.CopyFrom(other.Factions);
    }

    public void UpdateFactions(EncounterFormation formation)
    {
        formation.Factions.Clear();

        VectorSet<ReputationGroupId> classFactions = new();
        VectorSet<ReputationGroupId> capableFactions;
        VectorSet<uint> archetypes = new();
        bool haveArchetype = false;
        bool haveClass = false;

        foreach (FormationShip ship in formation.Ships)
        {
            if (ship.NpcShipArchetype.Id != 0)
            {
                haveArchetype = true;
                archetypes.Add(ship.NpcShipArchetype.Id);
            }
            else
            {
                VectorSet<ReputationGroupId> factions = new();
                Content.Factions.FindWithClasses(ship.Classes, factions);
                if (!haveClass)
                {
                    classFactions = factions;
                    haveClass = true;
                }
                else
                {
                    classFactions = VectorSet.Intersection(classFactions, factions);
                }
            }
        }

        if (haveArchetype)
        {
            VectorSet<ReputationGroupId> archetypeFactions = new();
            Content.Factions.FindWithShips(archetypes, archetypeFactions);
            capableFactions = haveClass ? VectorSet.Intersection(classFactions, archetypeFactions) : archetypeFactions;
        }
        else
        {
            capableFactions = classFactions;
        }

        if (capableFactions.Count == 0)
        {
            return;
        }

        SelectWeights(formation.Factions, this.Factions, capableFactions);
    }

    public bool PickFaction(EncounterFormation formation)
    {
        if (formation.Factions.Count == 0)
        {
            return false;
        }

        if (formation.HasFeelingToFormation)
        {
            WeightedVector<ReputationGroupId> choices = new();
            SelectFactions(choices, formation.Factions, formation.Feeling, Formations[formation.TargetFormationIndex].Faction);
            if (choices.Count == 0)
            {
                return false;
            }

            int choice = choices.Pick();
            if (choice != -1)
            {
                formation.Faction = choices[choice].value;
                return true;
            }
        }
        else
        {
            int choice = formation.Factions.Pick();
            if (choice != -1)
            {
                formation.Faction = formation.Factions[choice].value;
                return true;
            }
        }

        return false;
    }

    public void MakeShips(EncounterFormation formation, List<NpcShipInfo> ships, SystemZone zone, uint controller)
    {
        for (int index = 0; index < formation.Ships.Count; index++)
        {
            FormationShip ship = formation.Ships[index];
            NpcShipInfo info = new();
            info.Controller = controller;

            MetaBehaviorParameters behavior = new();
            info.Behavior = behavior;
            info.Level = (ship.Archetype ?? throw new InvalidOperationException("The formation's ship has no archetype.")).Level;
            if (index == 0)
            {
                behavior.Zone = new uint[] { zone.Zone };
                behavior.Type = formation.Behavior;
            }
            else
            {
                info.Behavior = null;
            }

            info.DespawnTime = (float)formation.Longevity;
            info.DespawnTimer = info.DespawnTime + info.DespawnTime;

            int count = (int)GameRandom.Range(ship.MinCount, ship.MaxCount);
            for (int shipIndex = 0; shipIndex < count; shipIndex++)
            {
                NpcShipInfo.ApplyArchetype(info, ship.Archetype, null, ship.Pilot.IsEmpty() ? null : ship.Pilot);
                if (shipIndex > 0)
                {
                    info.Behavior = null;
                }
                foreach (uint member in ship.MakeClass)
                {
                    info.Members.AddUnique(member);
                }
                ships.Add(info.Clone());
            }

            info.Delete();
        }
    }

    private static readonly uint s_classFreighter = NicknameId.Create("class_freighter");
    private static readonly uint s_classTransport = NicknameId.Create("class_transport");

    public void CreateShips(SpawnLocation spawn, MetaBehaviorRoute placement, EncounterFormation formation, List<NpcShipInfo> ships)
    {
        SystemInfo system = SystemInfo.Require(System);
        SystemZone zone = system.RequireZone(this.Zone);

        MakeShips(formation, ships, zone, spawn.Controller);
        if (GameApi.SinglePlayer() && spawn.Nearby && ships.Count != 0)
        {
            ships[0].DespawnTimer = 76.0f;
        }

        if (!NpcArrivals.ArriveEncounter(spawn, system, zone, formation.CreationDistance, formation.Arrival, placement, formation.Faction,
            ships))
        {
            foreach (NpcShipInfo info in ships)
            {
                info.Delete();
            }
            ships.Clear();
            return;
        }

        NameShips(ships, formation);
        NpcArrivals.SetNpcRoute(system, placement, ships[0]);
        if (ships[0].Behavior is { } leaderBehavior)
        {
            ((MetaBehaviorParameters)leaderBehavior).Route.CopyFrom(placement);
            if (leaderBehavior.Type == MetaBehaviorType.Trade)
            {
                WeightedVector<GoodCount> cargo = new();
                TraderCargo.PickCargo(ships[0], cargo);
                if (cargo.Count != 0)
                {
                    for (int shipIndex = 1; shipIndex < ships.Count; shipIndex++)
                    {
                        NpcShipInfo escort = ships[shipIndex];
                        if (escort.Members.Contains(s_classFreighter) ||
                            escort.Members.Contains(s_classTransport))
                        {
                            (GoodCount first, float weight) = cargo[0];
                            first.Count = 1;
                            cargo[0] = (first, weight);
                            TraderCargo.FitCargo(escort.ShipArchetype, cargo);
                            foreach ((GoodCount good, float _) in cargo)
                            {
                                escort.Cargo.Add(good);
                            }
                        }
                    }
                }
            }
        }

        Vector startPosition = ships[0].Position;
        Matrix3 startOrientation = ships[0].Orientation;
        Transform start = new(startOrientation, startPosition);
        IdString formationId = new();
        if (!formation.FormationByClass.IsEmpty())
        {
            FactionProperties.Require(formation.Faction).GetFormation(formation.FormationByClass.Id, ref formationId.Id);
        }
        else if (!formation.Formation.IsEmpty())
        {
            formationId = formation.Formation;
        }

        if (!formationId.IsEmpty() && ships.Count > 1)
        {
            NpcGroups.FormUpShips(ships, Formation.Require(formationId.Id), start);
        }

        foreach (NpcShipInfo info in ships)
        {
            SpacePop.AddEncounterShip((PlayerShip)spawn.PlayerShip, info);
        }
    }

    public bool Update(float time)
    {
        bool firstUpdate = LastUpdateTime == -1.0f;
        bool reroll = firstUpdate || time - LastUpdateTime >= Period;

        SystemInfo system = SystemInfo.Require(System);

        if (firstUpdate)
        {
            foreach (EncounterFormation formation in Formations)
            {
                UpdateFactions(formation);
            }
        }

        bool Repicks(EncounterFormation formation)
        {
            switch (formation.Reroll)
            {
                case RerollFrequency.Once:
                    return firstUpdate;
                case RerollFrequency.Synch:
                    return reroll;
                case RerollFrequency.Every:
                    return true;
            }
            return false;
        }

        foreach (EncounterFormation formation in Formations)
        {
            formation.Spawned.RemoveAll(ship => system.FindShip(ship) == null);
            if (reroll)
            {
                formation.CreatedSinceReroll = 0;
            }
            if (!formation.HasFeelingToFormation && Repicks(formation) && !PickFaction(formation))
            {
                return false;
            }
        }

        foreach (EncounterFormation formation in Formations)
        {
            if (formation.HasFeelingToFormation && Repicks(formation) && !PickFaction(formation))
            {
                return false;
            }
        }

        if (reroll)
        {
            Permutation = Permutations.Pick();
        }
        LastUpdateTime = time;
        return true;
    }

    public int Spawn(SpawnLocation spawn, ref bool forced, List<EncounterDensity> density)
    {
        PlayerShip ship = (PlayerShip)spawn.PlayerShip;
        int count = 0;

        foreach (EncounterFormationReference reference in Permutations[Permutation].value)
        {
            EncounterFormation formation = Formations[reference.FormationIndex];
            float attitude = 0.0f;
            Reputations.GetReputation(ship.RequiredReputation.GetReputation(), formation.Faction, ref attitude);
            if (GameApi.SinglePlayer() && attitude <= ReputationScale.Hostile && !SpacePop.GetHostileClamp())
            {
                continue;
            }

            if (ship.IsInCombat())
            {
                SystemZone zoneInfo = SystemInfo.Require(System).RequireZone(Zone);
                if ((uint)ship.GetThreatCount() >=
                    (uint)zoneInfo.Population.MaxBattleSize)
                {
                    continue;
                }
            }
            else
            {
                double peaceTime = ship.GetPeaceTime();
                float secondsInPeace = peaceTime == -1.0 ? -1.0f : (float)(GameSupport.GetGameTime() - peaceTime);
                if (secondsInPeace > 0.0f)
                {
                    if (secondsInPeace < SystemInfo.Require(System).RequireZone(Zone).Population.ReliefTime)
                    {
                        continue;
                    }
                }
                else if (peaceTime != -1.0)
                {
                    continue;
                }
            }

            if (reference.Forced == forced && (formation.AllowSimultaneous || formation.Spawned.Count == 0) &&
                (formation.TimesToCreate == -1 || formation.CreatedSinceReroll < formation.TimesToCreate) &&
                formation.Faction != ReputationGroupId.None)
            {
                bool archetypesFound = false;
                foreach (FormationShip formationShip in formation.Ships)
                {
                    if (formationShip.NpcShipArchetype.Id == 0)
                    {
                        formationShip.Archetype = Content.Factions.PickNpcShipArchetype(formation.Faction, formationShip.Classes, -1);
                    }
                    else
                    {
                        formationShip.Archetype = NpcShipArchetype.Find(formationShip.NpcShipArchetype.Id, ContentModule.Current._npcShipArchetypes);
                    }
                    archetypesFound = formationShip.Archetype != null;
                    if (!archetypesFound)
                    {
                        break;
                    }
                }

                if (archetypesFound)
                {
                    formation.CreatedSinceReroll++;
                    if (forced || CheckDensity(spawn.Transform, density, formation))
                    {
                        List<NpcShipInfo> ships = new();
                        List<NpcShip> created = new();
                        MetaBehaviorRoute placement = new();

                        CreateShips(spawn, placement, formation, ships);
                        if (ships.Count != 0)
                        {
                            SystemInfo system = SystemInfo.Require(System);
                            if (placement.Type == ArrivalMethod.Object)
                            {
                                system.CreateShips(ships, placement.Home, created);
                            }
                            else
                            {
                                system.CreateShips(ships, ObjectId.None, created);
                                if (spawn.Nearby)
                                {
                                    GcsPhantomHandler handler = (GcsPhantomHandler)GcsHandlers.Require(GcsHandlerKind.Phantom);
                                    foreach (NpcShip? npc in created)
                                    {
                                        handler.AddPendingHail(npc.GetId(), SpaceSupport.AnyPhantom, 30);
                                    }
                                }
                            }

                            foreach (NpcShip? npc in created)
                            {
                                formation.Spawned.Add(npc.GetId());
                            }
                        }
                        count = ships.Count;

                        foreach (NpcShipInfo info in ships)
                        {
                            info.Delete();
                        }
                    }
                }
            }

            if (count != 0 && !forced)
            {
                break;
            }
        }

        return count;
    }

    public bool CheckDensity(in Transform spawnTransform, List<EncounterDensity> density, EncounterFormation formation)
    {
        foreach (EncounterDensity restriction in density)
        {
            uint shipClass = restriction.ShipClass.Id;
            int count = 0;

            foreach (FormationShip ship in formation.Ships)
            {
                if (ship.Classes.Contains(shipClass) || ship.MakeClass.Contains(shipClass))
                {
                    count++;
                }
                else if (ship.NpcShipArchetype.Id != 0)
                {
                    NpcShipArchetype archetype = NpcShipArchetype.Require(ship.NpcShipArchetype.Id, ContentModule.Current._npcShipArchetypes);
                    if (archetype.NpcClass.Contains(shipClass))
                    {
                        count++;
                    }
                }
            }

            int nearCount = NpcGroups.CountShipsInView(SystemInfo.Require(System), spawnTransform, NpcRanges.Density, NpcRanges.DensityView,
                new global::System.ReadOnlySpan<uint>(in shipClass));
            if (count >= 1 && nearCount + count > restriction.MostShips)
            {
                return false;
            }
        }

        return true;
    }

    internal static void SelectWeights(WeightedVector<ReputationGroupId> result, WeightedVector<ReputationGroupId> weights, VectorSet<ReputationGroupId> keys)
    {
        foreach ((ReputationGroupId value, float weight) entry in weights)
        {
            if (keys.Contains(entry.value))
            {
                result.Add(entry);
            }
        }
    }

    internal static void SelectFactions(WeightedVector<ReputationGroupId> result, WeightedVector<ReputationGroupId> factions, FormationFeeling feeling, ReputationGroupId other)
    {
        result.Clear();
        foreach ((ReputationGroupId value, float weight) entry in factions)
        {
            bool match = feeling == FormationFeeling.Same ? entry.value == other : (Content.Factions.GetAttitude(entry.value, other) & (Attitude)feeling) != 0;
            if (match)
            {
                result.Add(entry);
            }
        }
    }

    internal static void NameShips(List<NpcShipInfo> ships, EncounterFormation formation)
    {
        NpcNameInfo name = new(ships[0].Behavior is { } behavior ? (uint)behavior.Type : 0, ships.Count, 0, StringId.None, 0);

        for (int index = 0; index < ships.Count; index++)
        {
            NpcShipInfo ship = ships[index];
            name.Level = ship.Level;
            name.ShipArchetype = ship.GetShipArchetype();

            NpcReputationInfo reputation = new();
            NpcNames.PickGender(formation.Faction, reputation);
            if (NpcNames.Create(formation.Faction, name, reputation, true))
            {
                NpcShipInfo.PickLooks(formation.Faction, reputation.Gender, ship);
                ship.Reputation.Release();
                NpcReputation.Create(reputation, ref ship.Reputation.Object);
            }
            if (index == 0)
            {
                NpcNames.GetFormationDesignation(reputation.Name, ref name.FirstName);
                int lastName = (int)name.LastName;
                NpcNames.GetFormationNumber(reputation.Name, ref lastName);
                name.LastName = (uint)lastName;
            }
            name.Number++;
        }
    }

    public Encounter()
    {
        System = SystemId.None;
        Zone = 0;
        Period = 0.0f;
        LastUpdateTime = -1.0f;
        Difficulty = -1;
    }

    public Encounter(IniFileReader ini, SystemId system)
    {
        this.System = system;
        Zone = 0;
        Period = 0.0f;
        LastUpdateTime = -1.0f;
        Difficulty = -1;
        Permutation = -1;
        Read(ini);
    }

    public void SetDifficulty(int level)
    {
        if (Difficulty != -1)
        {
            return;
        }

        Difficulty = level;
        foreach (EncounterFormation formation in Formations)
        {
            foreach (FormationShip ship in formation.Ships)
            {
                if (ship.Classes.Count != 0)
                {
                    int shipDifficulty = ship.Difficulty + Difficulty;
                    string name = $"diff{(shipDifficulty < 1 ? 1 : shipDifficulty)}";
                    ship.Classes.AddUnique(NicknameId.Create(name));
                }
            }
        }
    }

    public void Read(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("EncounterFormation"))
            {
                Formations.Add(new EncounterFormation(ini));
            }
            else if (ini.IsHeader("Creation"))
            {
                ReadCreation(ini);
            }
        }

        if (Permutations.Count == 0)
        {
            List<EncounterFormationReference> all = new();
            for (uint formationIndex = 0; formationIndex < (uint)Formations.Count; formationIndex++)
            {
                EncounterFormationReference entry = default;
                entry.FormationIndex = (int)formationIndex;
                entry.Forced = false;
                all.Add(entry);
            }
            Permutations.Add((all, 1.0f));
        }
    }

    public void ReadCreation(IniFileReader ini)
    {
        List<EncounterFormationReference> formations = new();
        EncounterFormationReference entry = default;

        while (ini.ReadValue())
        {
            formations.Clear();
            if (!ini.IsValue("permutation"))
            {
                continue;
            }

            string text = ini.GetValueString(0);
            int length = text.Length;
            int characterIndex = 0;

            while (characterIndex < length && text[characterIndex] == ' ')
            {
                characterIndex++;
            }
            entry.Forced = false;
            entry.FormationIndex = DoubleToInt(IniText.ParseNumber(text.Substring(characterIndex)));
            formations.Add(entry);
            while (characterIndex < length && text[characterIndex] >= '0' && text[characterIndex] <= '9')
            {
                characterIndex++;
            }
            while (characterIndex < length)
            {
                while (characterIndex < length && (text[characterIndex] == ' ' || text[characterIndex] == '+'))
                {
                    characterIndex++;
                }
                if (characterIndex == length)
                {
                    break;
                }
                if (text[characterIndex] == '*')
                {
                    CollectionsMarshal.AsSpan(formations)[^1].Forced = true;
                    characterIndex++;
                    continue;
                }
                if (text[characterIndex] < '0' || text[characterIndex] > '9')
                {
                    characterIndex++;
                    continue;
                }
                entry.FormationIndex = DoubleToInt(IniText.ParseNumber(text.Substring(characterIndex)));
                entry.Forced = false;
                formations.Add(entry);
                while (characterIndex < length && text[characterIndex] >= '0' && text[characterIndex] <= '9')
                {
                    characterIndex++;
                }
            }

            float weight = (float)ini.GetValueInt(1);
            Permutations.Add((new List<EncounterFormationReference>(formations), weight));
            if (!ini.IsValueEmpty(2))
            {
                Period = (float)ini.GetValueInt(2);
            }
        }
    }
}
