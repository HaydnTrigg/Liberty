using System;
using System.Collections.Generic;
using Liberty.Files.Ini;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content;

public class SpaceAttackParameterizer : RandomEncounterParameterizer
{
    public const string Name = "SPPzr";
    public float Elapsed;

    public override bool HandleEvent(RandomEncounterParameters parameters, ControllerMessage message)
    {
        SpaceAttackParameters spaceAttack = (SpaceAttackParameters)parameters;

        if (message is ShipDestroyedMessage)
        {
            Reset(parameters);
            return false;
        }
        if (message is not HeartbeatMessage heartbeat || parameters.Player == null)
        {
            return false;
        }

        PlayerShip? ship = parameters.Player.GetShip();
        SystemInfo? system = parameters.Player.GetSystem();
        if (ship == null || system == null || ship.InTradeLane())
        {
            return false;
        }

        parameters.System = system;
        if (!parameters.Target.IsValid)
        {
            ObjectId target = ObjectId.None;
            if (parameters.TargetName.Length != 0)
            {
                target = parameters.System.FindObjectId(parameters.TargetName, parameters.Controller);
            }
            if (target == ObjectId.None)
            {
                target = ship.GetId();
            }
            parameters.Target = target;
            parameters.TargetShip = target;
        }

        if (spaceAttack.Activation == AttackActivation.None)
        {
            spaceAttack.Activation = AttackActivation.Time;
        }

        bool start = false;
        if (spaceAttack.Activation == AttackActivation.Time)
        {
            if (spaceAttack.Time == 0.0f)
            {
                spaceAttack.Time = (float)GameRandom.Range(FloatToInt(spaceAttack.TimeMin), FloatToInt(spaceAttack.TimeMax));
            }

            if (Elapsed >= spaceAttack.Time)
            {
                spaceAttack.Time = 0.0f;
                Elapsed = 0.0f;
                start = true;
            }
            else
            {
                Elapsed += heartbeat.Seconds;
            }
        }
        else if (spaceAttack.Activation == AttackActivation.Location)
        {
            if (SpaceGeometry.GetDistanceSquared(parameters.Target, spaceAttack.Location) <= spaceAttack.LocationRadiusSquared)
            {
                start = true;
            }
        }

        if (parameters.Faction == ReputationGroupId.None)
        {
            Vector position = default;
            Matrix3 orientation = new Matrix3();
            if (!SpaceObjects.GetLocation(parameters.Target, ref position, ref orientation) ||
                (spaceAttack.Zone = parameters.System.FindSmallestZone(position)) == null ||
                spaceAttack.Zone.GetPopulation() == null)
            {
                start = false;
            }
        }

        if (!start)
        {
            return false;
        }

        if (parameters.Pilot.IsEmpty())
        {
            parameters.Pilot = "pilot_0";
        }

        if (parameters.Encounters == 0)
        {
            if (parameters.MinEncounters == 0)
            {
                parameters.MinEncounters = 1;
            }
            if (parameters.MaxEncounters == 0)
            {
                parameters.MaxEncounters = 3;
            }
            parameters.Encounters = (int)GameRandom.Range(parameters.MinEncounters, parameters.MaxEncounters);
        }

        if (parameters.Spawns.Count == 0)
        {
            parameters.Spawns.Add((new Vector(0.0f, (float)GameRandom.Range(0, 200), -3000.0f), 80.0f));
            parameters.Spawns.Add((new Vector(2000.0f, (float)GameRandom.Range(0, 200), -3500.0f), 2.5f));
            parameters.Spawns.Add((new Vector(-2000.0f, (float)GameRandom.Range(0, 200), -3500.0f), 2.5f));
        }

        if (parameters.Faction == ReputationGroupId.None)
        {
            VectorSet<ReputationGroupId> factions = new();
            foreach ((RandomEncounterParameters.ShipGroup group, float _) in parameters.Groups)
            {
                foreach ((VectorSet<uint> classes, float _) in group.Choices)
                {
                    VectorSet<ReputationGroupId> fliers = new();
                    Factions.FindWithClass(classes, fliers);
                    foreach (ReputationGroupId faction in fliers)
                    {
                        if (!factions.Contains(faction))
                        {
                            factions.Add(faction);
                        }
                    }
                }
            }

            List<(ReputationGroupId faction, float weight)> candidates = new();
            Factions.FindInZone(spaceAttack.RequiredZone.RequiredPopulation, factions, candidates);

            List<(ReputationGroupId faction, float weight)> hostile = new();
            if (ship.GetId() == parameters.Target)
            {
                Factions.FindHostile(candidates, parameters.Player.GetReputation(), hostile);
            }
            else
            {
                int reputation = 0;
                SpaceObjects.GetReputation(parameters.Target, ref reputation);
                Factions.FindHostile(candidates, reputation, hostile);
            }

            if (hostile.Count == 0)
            {
                return false;
            }

            parameters.Faction = hostile[GameRandom.ElementIndex(hostile)].faction;
            foreach ((RandomEncounterParameters.ShipGroup group, float _) in parameters.Groups)
            {
                group.Choices.RemoveAll(choice => !Factions.HasShipClass(parameters.Faction, choice.Value));
            }
        }

        return true;
    }

    public override void Read(RandomEncounterParameters parameters, IniReader ini)
    {
        SpaceAttackParameters spaceAttack = (SpaceAttackParameters)parameters;
        IniPosition state = IniPosition.Start;
        state = ini.Position;

        if (ini.IsHeader("RandomEncounter") || ini.IsHeader("MsnRandEnc"))
        {
            while (ini.ReadValue())
            {
                if (ini.IsValue("label"))
                {
                    parameters.Labels.Add(NicknameId.Create(ini.GetString(0)));
                }
                else if (ini.IsValue("activation_type"))
                {
                    string type = ini.GetString(0);
                    if (string.Equals(type, "location", StringComparison.OrdinalIgnoreCase))
                    {
                        if (spaceAttack.Activation == AttackActivation.None)
                        {
                            spaceAttack.Location.X = (float)ini.GetNumber(1);
                            spaceAttack.Location.Y = (float)ini.GetNumber(2);
                            spaceAttack.Location.Z = (float)ini.GetNumber(3);
                            double radius = ini.GetNumber(4);
                            spaceAttack.LocationRadiusSquared = Numbers.TruncateToInt(radius * radius);
                            spaceAttack.Activation = AttackActivation.Location;
                        }
                    }
                    else if (string.Equals(type, "time", StringComparison.OrdinalIgnoreCase) && spaceAttack.Activation == AttackActivation.None)
                    {
                        spaceAttack.TimeMin = (float)ini.GetNumber(1);
                        spaceAttack.TimeMax = (float)ini.GetNumber(2);
                        spaceAttack.Time = (float)(
                            GameRandom.Range(FloatToInt(spaceAttack.TimeMin), FloatToInt(spaceAttack.TimeMax)));
                        spaceAttack.Activation = AttackActivation.Time;
                    }
                }
                else if (ini.IsValue("target_ship_name"))
                {
                    parameters.TargetName = ini.GetString(0);
                }
                else if (ini.IsValue("formation"))
                {
                    RandomEncounterParameters.ShipGroup group = new();
                    group.Name = ini.GetString(0);
                    group.Formation = Formation.Find(NicknameId.Create(ini.GetString(0)));
                    group.Weight = (float)ini.GetNumber(1);
                    group.MinShips = ini.GetInt(2);
                    group.MaxShips = ini.GetInt(3);

                    for (uint valueIndex = 4; !ini.IsEmpty(valueIndex); valueIndex += 2)
                    {
                        string name = NameLimits.Cut(ini.GetString(valueIndex), NameLimits.LongName);
                        VectorSet<uint>? shipClass = ShipClasses.Find(NicknameId.Create(name));
                        if (shipClass != null && shipClass.Count != 0)
                        {
                            float weight = (float)ini.GetNumber(valueIndex + 1);
                            group.Choices.Add((new VectorSet<uint>(shipClass), weight));
                        }
                    }

                    parameters.Groups.Add((group, group.Weight));
                }
                else if (ini.IsValue("formation_position"))
                {
                    Vector position = default;
                    position.X = (float)ini.GetNumber(0);
                    position.Y = (float)ini.GetNumber(1);
                    position.Z = (float)ini.GetNumber(2);
                    parameters.Spawns.Add((position, 1.0f));
                }
                else if (ini.IsValue("orientation"))
                {
                    parameters.SpawnAngle = (float)ini.GetNumber(0) * MathConstants.DegreesToRadians;
                    if (!ini.IsEmpty(1))
                    {
                        parameters.SpawnDistance = (float)ini.GetNumber(1);
                    }
                }
                else if (ini.IsValue("radius"))
                {
                    parameters.EmptyRadius = DoubleToInt(ini.GetNumber(0));
                }
                else if (ini.IsValue("attacker_rep_name"))
                {
                    Reputations.GetReputationGroup(ref parameters.Faction, ini.GetString(0));
                }
                else if (ini.IsValue("attacker_rep"))
                {
                    parameters.Faction = new ReputationGroupId((uint)ini.GetInt(0));
                }
                else if (ini.IsValue("pilot"))
                {
                    parameters.Pilot = ini.GetString(0);
                }
                else if (ini.IsValue("pilot_id"))
                {
                    parameters.Pilot.Id = (uint)ini.GetInt(0);
                }
                else if (ini.IsValue("num_forms"))
                {
                    parameters.MinEncounters = ini.GetInt(0);
                    parameters.MaxEncounters = ini.GetInt(1);
                    parameters.Encounters = (int)GameRandom.Range(parameters.MinEncounters, parameters.MaxEncounters);
                }
                else if (ini.IsValue("arrival_obj"))
                {
                    string value = ini.GetString(0);
                    parameters.LaunchObject = new ObjectId(Numbers.ParseInt(value) == 0 ? GameApi.GetNicknameId(value) : (uint)ini.GetInt(0));
                }
            }
        }

        ini.Position = state;
    }

    public override void Reset(RandomEncounterParameters parameters)
    {
        parameters.Target = ObjectId.None;
        ((SpaceAttackParameters)parameters).Time = 0.0f;
        Elapsed = 0.0f;
    }
}
