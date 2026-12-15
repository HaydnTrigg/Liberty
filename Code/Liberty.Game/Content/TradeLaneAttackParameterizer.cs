using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content;

public class TradeLaneAttackParameterizer : RandomEncounterParameterizer
{
    public TradeLaneAttackParameterizer()
    {
        AttackWaiting = false;
    }

    public const string Name = "TLPzr";
    public bool AttackWaiting;
    private const float RingRangeSquared = 10000.0f * 10000.0f;

    public override bool HandleEvent(RandomEncounterParameters parameters, ControllerMessage message)
    {
        TradeLaneAttackParameters tradeLaneAttack = (TradeLaneAttackParameters)parameters;
        bool start = false;

        if (message is ShipDestroyedMessage)
        {
            Reset(parameters);
        }
        else if (message is TradelaneEnterMessage lane)
        {
            PlayerShip? ship = parameters.RequiredPlayer.Ship;
            if (AttackWaiting || ship == null || lane.Ship != ship.GetId())
            {
                return false;
            }

            TradeLaneRings rings = new();
            ref ObjectId targetRing = ref tradeLaneAttack.TargetRing;
            if (targetRing == ObjectId.None)
            {
                int roll = GameRandom.Next(101);
                if (roll > tradeLaneAttack.AttackChance)
                {
                    tradeLaneAttack.AttackChance += 15;
                    return false;
                }

                tradeLaneAttack.EntryRing = lane.FirstRing;
                tradeLaneAttack.NextRing = lane.SecondRing;
                parameters.System = SystemInfo.Get(lane.System);
                parameters.RequiredSystem.GetTradeLane(tradeLaneAttack.EntryRing, rings);
                FindApproach(tradeLaneAttack, rings);
                if (rings.Count == 0)
                {
                    return false;
                }

                targetRing = rings[GameRandom.ElementIndex(rings)].Ring;
                parameters.TargetShip = targetRing;
            }
            else
            {
                parameters.TargetShip = targetRing;
                tradeLaneAttack.EntryRing = lane.FirstRing;
                tradeLaneAttack.NextRing = lane.SecondRing;
                parameters.System = SystemInfo.Get(lane.System);
                parameters.RequiredSystem.GetTradeLane(targetRing, rings);
                FindApproach(tradeLaneAttack, rings);
            }

            if (parameters.Spawns.Count == 0)
            {
                int direction = (int)tradeLaneAttack.Direction;
                parameters.Spawns.Add((new Vector(0.0f, 0.0f, (float)(3000 * direction)), 80.0f));
                parameters.Spawns.Add((new Vector(1250.0f, 0.0f, (float)(4000 * direction)), 2.5f));
                parameters.Spawns.Add((new Vector(-1250.0f, 0.0f, (float)(4000 * direction)), 2.5f));
                parameters.Spawns.Add((new Vector(2000.0f, 0.0f, (float)(5000 * direction)), 5.0f));
                parameters.Spawns.Add((new Vector(-2000.0f, 0.0f, (float)(5000 * direction)), 5.0f));
                parameters.Spawns.Add((new Vector(0.0f, 0.0f, (float)(6750 * direction)), 5.0f));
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

            Vector position = default;
            Matrix3 orientation = new Matrix3();
            SpaceObjects.GetLocation(targetRing, ref position, ref orientation);
            tradeLaneAttack.Zone = parameters.RequiredSystem.FindSmallestZone(position);
            if (tradeLaneAttack.Zone == null)
            {
                return false;
            }

            if (parameters.Faction == ReputationGroupId.None)
            {
                WeightedVector<ReputationGroupId>? population = tradeLaneAttack.Zone.GetPopulation();
                if (population == null)
                {
                    return false;
                }

                VectorSet<ReputationGroupId> factions = new();
                for (int encounterIndex = 0; encounterIndex < parameters.Encounters; encounterIndex++)
                {
                    int groupIndex = parameters.Groups.Pick();
                    if (groupIndex == -1)
                    {
                        continue;
                    }
                    foreach ((VectorSet<uint> classes, float _) in parameters.Groups[groupIndex].Value.Choices)
                    {
                        VectorSet<ReputationGroupId> fliers = new();
                        Factions.FindWithClass(classes, fliers);
                        factions.AddUnique(fliers);
                    }
                }

                List<(ReputationGroupId faction, float weight)> candidates = new();
                List<(ReputationGroupId faction, float weight)> hostile = new();
                Factions.FindInZone(population, factions, candidates);
                Factions.FindHostile(candidates, parameters.RequiredPlayer.GetReputation(), hostile);
                if (hostile.Count == 0)
                {
                    targetRing = ObjectId.None;
                    return false;
                }

                parameters.Faction = hostile[GameRandom.ElementIndex(hostile)].faction;
                foreach ((RandomEncounterParameters.ShipGroup group, float _) in parameters.Groups)
                {
                    group.Choices.RemoveAll(choice => !Factions.HasShipClass(parameters.Faction, choice.Value));
                }
            }

            AttackWaiting = true;
        }
        else if (message is HeartbeatMessage)
        {
            if (AttackWaiting)
            {
                ObjectId ship = parameters.RequiredPlayer.RequiredShip.GetId();
                float distanceSquared = SpaceGeometry.GetDistanceSquared(tradeLaneAttack.TargetRing, ship);
                if (distanceSquared >= 0.0f && distanceSquared <= RingRangeSquared)
                {
                    start = true;
                }
            }

            if (!parameters.Target.IsValid)
            {
                ObjectId target = ObjectId.None;
                if (parameters.TargetName.Length != 0)
                {
                    target = parameters.RequiredSystem.FindObjectId(parameters.TargetName, parameters.Controller);
                }
                if (target == ObjectId.None)
                {
                    target = parameters.RequiredPlayer.RequiredShip.GetId();
                }
                parameters.Target = target;
            }
        }
        else if (message is SystemEnterMessage)
        {
            if (tradeLaneAttack.AttackChance <= 50)
            {
                tradeLaneAttack.AttackChance = tradeLaneAttack.AttackChanceReadIn;
            }
        }

        return start;
    }

    public override void Read(RandomEncounterParameters parameters, IniFileReader ini)
    {
        TradeLaneAttackParameters tradeLaneAttack = (TradeLaneAttackParameters)parameters;
        IniFileReader.State state = new();
        ini.GetState(state);

        if (ini.IsHeader("RandomEncounter") || ini.IsHeader("MsnRandEnc"))
        {
            while (ini.ReadValue())
            {
                if (ini.IsValue("target_tradelane_name"))
                {
                    tradeLaneAttack.TargetRing = ObjectId.FromNickname(ini.GetValueString(0));
                }
                else if (ini.IsValue("target_tradelane"))
                {
                    tradeLaneAttack.TargetRing = new ObjectId((uint)ini.GetValueInt(0));
                }
                else if (ini.IsValue("target_ship_name"))
                {
                    parameters.TargetName = ini.GetValueString(0);
                }
                else if (ini.IsValue("attacker_rep_name"))
                {
                    Reputations.GetReputationGroup(ref parameters.Faction, ini.GetValueString(0));
                }
                else if (ini.IsValue("attacker_rep"))
                {
                    parameters.Faction = new ReputationGroupId((uint)ini.GetValueInt(0));
                }
                else if (ini.IsValue("pilot"))
                {
                    parameters.Pilot = ini.GetValueString(0);
                }
                else if (ini.IsValue("pilot_id"))
                {
                    parameters.Pilot.Id = (uint)ini.GetValueInt(0);
                }
                else if (ini.IsValue("tl_attack_chance"))
                {
                    tradeLaneAttack.AttackChanceReadIn = ini.GetValueInt(0);
                    tradeLaneAttack.AttackChance = ini.GetValueInt(0);
                }
                else if (ini.IsValue("tl_attack_chance_read_in"))
                {
                    tradeLaneAttack.AttackChanceReadIn = ini.GetValueInt(0);
                }
                else if (ini.IsValue("formation") || ini.IsValue("saved_formation"))
                {
                    RandomEncounterParameters.ShipGroup group = new();
                    if (ini.IsValue("formation"))
                    {
                        group.Name = ini.GetValueString(0);
                        group.Formation = Formation.Find(NicknameId.Create(ini.GetValueString(0)));
                    }
                    else
                    {
                        group.Name.Id = (uint)ini.GetValueInt(0);
                        group.Formation = Formation.Find((uint)ini.GetValueInt(0));
                    }
                    group.Weight = ini.GetValueFloat(1);
                    group.MinShips = ini.GetValueInt(2);
                    group.MaxShips = ini.GetValueInt(3);

                    for (uint valueIndex = 4; !ini.IsValueEmpty(valueIndex); valueIndex += 2)
                    {
                        VectorSet<uint>? shipClass = ShipClasses.Find(NicknameId.Create(ini.GetValueString(valueIndex)));
                        if (shipClass != null && shipClass.Count != 0 && !ini.IsValueEmpty(valueIndex + 1))
                        {
                            float weight = ini.GetValueFloat(valueIndex + 1);
                            group.Choices.Add((new VectorSet<uint>(shipClass), weight));
                        }
                    }

                    parameters.Groups.Add((group, group.Weight));
                }
                else if (ini.IsValue("orientation"))
                {
                    parameters.SpawnAngle = ini.GetValueFloat(0) * MathConstants.DegreesToRadians;
                    if (!ini.IsValueEmpty(1))
                    {
                        parameters.SpawnDistance = ini.GetValueFloat(1);
                    }
                }
                else if (ini.IsValue("radius"))
                {
                    parameters.EmptyRadius = FloatToInt(ini.GetValueFloat(0));
                }
                else if (ini.IsValue("label"))
                {
                    parameters.Labels.Add(NicknameId.Create(ini.GetValueString(0)));
                }
                else if (ini.IsValue("num_forms"))
                {
                    parameters.MinEncounters = ini.GetValueInt(0);
                    parameters.MaxEncounters = ini.GetValueInt(1);
                    parameters.Encounters = (int)GameRandom.Range(parameters.MinEncounters, parameters.MaxEncounters);
                }
            }
        }

        ini.SetState(state);
    }

    public override void Reset(RandomEncounterParameters parameters)
    {
        TradeLaneAttackParameters tradeLaneAttack = (TradeLaneAttackParameters)parameters;
        AttackWaiting = false;
        parameters.Target = ObjectId.None;
        tradeLaneAttack.AttackChance = tradeLaneAttack.AttackChanceReadIn;
        tradeLaneAttack.TargetRing = ObjectId.None;
    }

    private static void FindApproach(TradeLaneAttackParameters tradeLaneAttack, TradeLaneRings rings)
    {
        for (int index = 0; index < rings.Count; index++)
        {
            if (rings[index].Ring != tradeLaneAttack.NextRing)
            {
                continue;
            }

            ObjectId next = ObjectId.None;
            ObjectId previous = ObjectId.None;
            SpaceObjects.GetTradelaneNextAndPrevious(rings[index].Ring, ref next, ref previous);
            if (next == tradeLaneAttack.EntryRing)
            {
                tradeLaneAttack.Direction = PathDirection.Backward;
                rings.RemoveRange(index, rings.Count - index);
                if (rings.Count > 0)
                {
                    rings.RemoveAt(0);
                }
            }
            else
            {
                tradeLaneAttack.Direction = PathDirection.Forward;
                rings.RemoveRange(0, index);
                if (rings.Count > 0)
                {
                    rings.RemoveAt(rings.Count - 1);
                }
            }
            return;
        }
    }
}
