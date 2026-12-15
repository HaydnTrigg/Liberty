using System.Collections.Generic;
using System.IO;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Space;
using Liberty.Game.Server.Space;
using static System.FormattableString;

namespace Liberty.Game.Content;

public class TradeLaneAttackParameters : RandomEncounterParameters
{
    public const string Name = "TLParams";
    public int AttackChance;
    public int AttackChanceReadIn;
    public PathDirection Direction;
    public ObjectId EntryRing;
    public ObjectId NextRing;
    public ObjectId TargetRing;
    public SystemZone? Zone;
    public SystemZone RequiredZone => Zone ?? throw new System.InvalidOperationException("The attack has no zone.");

    public TradeLaneAttackParameters()
    {
        AttackChance = 20;
        AttackChanceReadIn = 20;
        Direction = PathDirection.Forward;
        EntryRing = ObjectId.None;
        NextRing = ObjectId.None;
        TargetRing = ObjectId.None;
        Zone = null;
    }

    public override void Dump(TextWriter file)
    {
        file.WriteLine("encounter_type = TL_Attack");
        file.WriteLine(Invariant($"tl_attack_chance = {AttackChance}"));
        file.WriteLine(Invariant($"tl_attack_chance_read_in = {AttackChanceReadIn}"));

        foreach ((RandomEncounterParameters.ShipGroup group, float _) in Groups)
        {
            file.Write(Invariant($"saved_formation = {group.Name.Id}, {group.Weight:F6}, {group.MinShips}, {group.MaxShips}"));
            foreach ((VectorSet<uint> classes, float weight) in group.Choices)
            {
                IdString shipClass = new();
                ShipClasses.Pick(ref shipClass, classes);
                file.Write(Invariant($", {shipClass.Id}, {weight:F6}"));
            }
            file.WriteLine();
        }

        if (MinEncounters != 0)
        {
            if (MaxEncounters == 0)
            {
                MaxEncounters = Groups.Count;
            }
            file.WriteLine(Invariant($"num_forms = {MinEncounters}, {MaxEncounters}"));
        }

        if (TargetRing != ObjectId.None)
        {
            file.WriteLine(Invariant($"target_tradelane = {TargetRing}"));
        }

        if (TargetName.Length != 0)
        {
            file.WriteLine(Invariant($"target_ship_name = {TargetName}"));
        }

        if (Faction != ReputationGroupId.None)
        {
            file.WriteLine(Invariant($"attacker_rep = {Faction}"));
        }

        if (Pilot.Id != 0)
        {
            file.WriteLine(Invariant($"pilot_id = {Pilot.Id}"));
        }
    }

    public void CreateShips(in Transform spawn, int count, DirectiveList directives, List<VectorSet<uint>>? classes, List<string>? names)
    {
        int groupIndex = Groups.Pick();
        if (groupIndex == -1)
        {
            return;
        }
        RandomEncounterParameters.ShipGroup group = Groups[groupIndex].Value;
        if (count == -1)
        {
            count = (int)GameRandom.Range(group.MinShips, group.MaxShips);
        }
        group.ShipCount = count;

        List<NpcShipInfo> ships = new();
        for (int shipIndex = 0; shipIndex < group.ShipCount; shipIndex++)
        {
            NpcShipInfo info = new();
            string nickname = info.Nickname;
            GetShipName(ref nickname, names);
            info.Nickname = nickname;
            info.Controller = Controller;
            info.Position = spawn.Translation;
            info.Orientation = spawn.Orientation;
            info.DespawnTime = NpcDespawnTime.InWing;
            foreach (uint id in Labels)
            {
                info.Labels.Add(id);
            }

            VectorSet<uint> choice;
            if (classes == null)
            {
                int choiceIndex = group.Choices.Pick();
                if (choiceIndex == -1)
                {
                    info.Delete();
                    continue;
                }
                choice = group.Choices[choiceIndex].Value;
            }
            else
            {
                choice = classes[shipIndex];
            }

            NpcShipArchetype? shipArchetype = Factions.PickNpcShipArchetype(Faction, choice, -1);
            if (shipArchetype == null)
            {
                info.Delete();
                continue;
            }

            NpcReputationInfo reputation = new();
            NpcNames.PickGender(Faction, reputation);
            if (NpcNames.Create(Faction, new NpcNameInfo(), reputation, true))
            {
                NpcShipInfo.PickLooks(Faction, reputation.Gender, info);
                NpcShipInfo.ApplyArchetype(info, shipArchetype, Pilot, null);
                info.Personality.Job.ScanChance = 1.0f;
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

        SystemPatrolPath? path = RequiredZone.GetPath();
        if (ships.Count == 0 || path == null)
        {
            foreach (NpcShipInfo ship in ships)
            {
                ship.Delete();
            }
            return;
        }
        List<(uint start, uint end)> segments = new();
        path.GetZoneSegments(RequiredZone.Zone, segments);
        if (segments.Count == 0)
        {
            foreach (NpcShipInfo ship in ships)
            {
                ship.Delete();
            }
            return;
        }
        (uint start, uint end) segment = segments[GameRandom.Index(segments.Count)];

        MetaBehaviorRoute route = new();
        route.Patrol.Path = path;
        route.Patrol.PathDirection = GameRandom.Index(2) != 0 ? PathDirection.Forward : PathDirection.Backward;
        route.Patrol.PathStart = route.Patrol.PathDirection == PathDirection.Forward ? (int)segment.end : (int)segment.start;

        NpcShipInfo leader = ships[0];
        MetaBehaviorParameters behavior = new MetaBehaviorParameters(MetaBehaviorType.PatrolPath, null);
        leader.Behavior = behavior;
        behavior.Route.CopyFrom(route);
        behavior.Zone = new uint[] { RequiredZone.Zone };
        NpcArrivals.SetNpcRoute(RequiredSystem, behavior.Route, leader);

        NpcGroups.FormUpShips(ships, group.Formation, spawn);
        RequiredSystem.CreateShips(ships, ObjectId.None, null);
        foreach (NpcShipInfo ship in ships)
        {
            ship.Delete();
        }
    }

    public override void Spawn(bool now)
    {
        SpaceObjects.DrainShields(TargetRing);

        if (now)
        {
            base.Spawn(true);
            return;
        }

        Vector position = default;
        Matrix3 orientation = new Matrix3();
        ShipCounter = 0;
        SpaceObjects.GetLocation(TargetShip, ref position, ref orientation);

        WeightedList<Vector> choices = new();
        choices.AddRange(Spawns);
        Matrix3 halfTurn = new Matrix3();
        halfTurn.SetYRotation(MathConstants.Pi);

        DirectiveList directives = new();
        NpcDelayDirective directive = (NpcDelayDirective)NpcDirective.Require(NpcDirectiveType.Delay);
        directive.SetDelay(25.0f);
        directive.Operation.FireWeapons = ShipAi.DirectivePriority.MayFight;
        directives.Add(directive);

        Transform spawnAt = Transform.Identity;
        for (int encounterIndex = 0; encounterIndex < Encounters; encounterIndex++)
        {
            int choice = choices.Pick();
            if (choice == -1)
            {
                break;
            }
            spawnAt.Translation = position + orientation * choices[choice].Value;
            choices.RemoveAt(choice);
            spawnAt.Orientation = halfTurn * orientation;
            CreateShips(spawnAt, -1, directives, null, null);
        }

        Encounters = 0;
    }
}
