using System;
using System.Collections.Generic;
using System.IO;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content;

public abstract class RandomEncounterParameters
{
    public class ShipGroup
    {
        public ShipGroup()
        {
            Formation = null;
            Weight = 0.0f;
            MinShips = 0;
            MaxShips = 0;
            ShipCount = 0;
        }

        public Formation? Formation;

        public IdString Name = new();

        public float Weight;

        public int MinShips;

        public int MaxShips;

        public int ShipCount;

        public WeightedList<VectorSet<uint>> Choices = new();
    }

    public abstract void Dump(TextWriter file);

    public void GetShipName(ref string name, List<string>? names)
    {
        if (names == null)
        {
            name = $"rand_enc_ship_{ShipCounter}";
            ShipCounter++;
        }
        else
        {
            name = NameLimits.Cut(names[0], NameLimits.Nickname);
            names.RemoveAt(0);
        }
    }

    public SystemInfo? System;

    public uint Controller;

    public ContentPlayer? Player;

    public SystemInfo RequiredSystem => System ?? throw new InvalidOperationException("The encounter has no system.");

    public ContentPlayer RequiredPlayer => Player ?? throw new InvalidOperationException("The encounter has no player.");

    public ReputationGroupId Faction;

    public IdString Pilot = new();

    public List<uint> Labels = new();

    public WeightedList<Vector> Spawns = new();

    public int ShipsCreated;

    public int Encounters;

    public int MinEncounters;

    public int MaxEncounters;

    public WeightedList<RandomEncounterParameters.ShipGroup> Groups = new();

    public string TargetName { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";

    public ObjectId Target;

    public ObjectId TargetShip;

    public ObjectId LaunchObject;

    public float SpawnAngle;

    public float SpawnDistance;

    public int EmptyRadius;

    public int ShipCounter;

    public RandomEncounterParameters()
    {
        System = null;
        Controller = 0;
        Player = null;
        Faction = ReputationGroupId.None;
        ShipsCreated = 0;
        Encounters = 0;
        MinEncounters = 0;
        MaxEncounters = 0;
        Target = ObjectId.None;
        TargetShip = ObjectId.None;
        LaunchObject = ObjectId.None;
        SpawnAngle = MathConstants.Pi / 2.0f;
        SpawnDistance = 2500.0f;
        EmptyRadius = 7;
        ShipCounter = 0;
    }

    public void CreateShips(in Transform spawn, int count, DirectiveList directives, List<(VectorSet<uint> Value, float Weight)>? classes, List<string>? names, ShipAi.DirectivePriority priority, ObjectId launchObject)
    {
        SystemInfo? system = RequiredPlayer.GetSystem();
        if (system == null)
        {
            return;
        }

        int groupIndex = Groups.Pick();
        if (groupIndex == -1)
        {
            return;
        }

        RandomEncounterParameters.ShipGroup shipGroup = Groups[groupIndex].Value;
        if (count == -1)
        {
            shipGroup.ShipCount = (int)GameRandom.Range(shipGroup.MinShips, shipGroup.MaxShips);
        }
        else
        {
            shipGroup.ShipCount = count;
        }

        List<NpcShipInfo> ships = new();
        ShipsCreated += shipGroup.ShipCount;

        for (int shipIndex = 0; shipIndex < shipGroup.ShipCount; shipIndex++)
        {
            NpcShipInfo info = new();
            string nickname = info.Nickname;
            GetShipName(ref nickname, names);
            info.Nickname = nickname;
            info.Controller = Controller;
            info.Position = spawn.Translation;
            info.Orientation = spawn.Orientation;
            info.DespawnTime = !launchObject.IsValid ? NpcDespawnTime.InWing : NpcDespawnTime.Never;
            info.Priority = priority;
            foreach (uint id in Labels)
            {
                info.Labels.Add(id);
            }

            VectorSet<uint> choice;
            if (classes == null)
            {
                int picked = shipGroup.Choices.Pick();
                if (picked == -1)
                {
                    DeleteShips(ships);
                    return;
                }
                choice = new VectorSet<uint>(shipGroup.Choices[picked].Value);
            }
            else
            {
                choice = new VectorSet<uint>(classes[shipIndex].Value);
            }

            IdString shipClass = new();
            ShipClasses.Pick(ref shipClass, choice);

            VectorSet<uint> pickedClasses = new();
            pickedClasses.AddUnique(shipClass.Id);

            NpcShipArchetype? shipArchetype = Factions.PickNpcShipArchetype(Faction, pickedClasses, -1);
            if (shipArchetype == null)
            {
                shipArchetype = Factions.PickNpcShipArchetype(Faction, choice, -1);
            }
            if (shipArchetype == null)
            {
                DeleteShips(ships);
                return;
            }

            NpcReputationInfo reputation = new();
            NpcNames.PickGender(Faction, reputation);
            if (NpcNames.Create(Faction, new NpcNameInfo(), reputation, true))
            {
                NpcShipInfo.PickLooks(Faction, reputation.Gender, info);
                NpcShipInfo.ApplyArchetype(info, shipArchetype, null, null);
                info.Reputation.Release();
                NpcReputation.Create(reputation, ref info.Reputation.Object);
            }
            info.Level = shipArchetype.Level;

            if (shipIndex == 0)
            {
                info.Directives.CopyFrom(directives);
            }
            ships.Add(info);
        }

        NpcGroups.FormUpShips(ships, shipGroup.Formation, spawn);
        system.CreateShips(ships, launchObject, null);
        DeleteShips(ships);
    }

    public virtual void Spawn(bool now)
    {
        Vector position = default;
        Matrix3 orientation = new Matrix3();

        ShipCounter = 0;
        ShipsCreated = 0;
        SpaceObjects.GetLocation(TargetShip, ref position, ref orientation);

        WeightedList<Vector> choices = new();
        choices.AddRange(Spawns);
        Matrix3 turn = new Matrix3();
        turn.SetYRotation(MathConstants.Pi);

        DirectiveList directives = new();
        NpcGotoDirective directive = (NpcGotoDirective)NpcDirective.Require(NpcDirectiveType.GotoShip);
        directive.SetTarget(Target, 200.0f, -1.0f);
        directive.Operation.ForceCruise = false;
        directive.Operation.KeepMoving = true;
        directives.Add(directive);

        for (int encounterIndex = 0; encounterIndex < Encounters; encounterIndex++)
        {
            int choiceIndex = choices.Pick();

            Transform origin = Transform.Identity;
            origin.Translation = position;
            origin.Orientation = orientation;

            Transform placement = Transform.Identity;
            SpaceGeometry.GetRandomPlacement(origin, SpawnAngle, SpawnDistance, ref placement);

            SystemInfo? system = RequiredPlayer.GetSystem();
            if (system != null && EmptyRadius > 0)
            {
                float radius = (float)EmptyRadius;
                bool empty = true;
                SpaceObjects.IsPositionEmpty(system.GetId(), placement.Translation, radius, ref empty);
                if (!empty)
                {
                    SpaceObjects.GetEmptyPosition(system.GetId(), placement, radius, radius,
                        SpaceObjects.PositionSelectionType.Box, ref placement.Translation);
                }
            }

            Transform spawnAt = placement;
            if (choiceIndex != -1)
            {
                choices.RemoveAt(choiceIndex);
            }
            spawnAt.Orientation = turn * orientation;
            CreateShips(spawnAt, -1, directives, null, null, ShipAi.DirectivePriority.HoldFire, LaunchObject);
        }

        Encounters = 0;
    }

    private static void DeleteShips(List<NpcShipInfo> ships)
    {
        foreach (NpcShipInfo ship in ships)
        {
            ship.Delete();
        }
    }
}
