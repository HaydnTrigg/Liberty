using System;

namespace Liberty.Game.Common.Ai;

public class LootBehavior : Behavior
{
    public class LootTarget
    {
        public void Clear()
        {
            Object.Set(null);
        }

        public Watcher<SpaceObject> Object = new();

        protected virtual void Destruct()
        {
            Object.Delete();
        }

        public void Delete() => Destruct();
    }

    public bool IsWanted(ArchetypeId equipment)
    {
        for (int cargoIndex = 0; cargoIndex < Pilot.Personality.Job.WantedCargoCount; cargoIndex++)
        {
            if (Pilot.Personality.Job.WantedCargo[cargoIndex] == equipment)
            {
                return true;
            }
        }
        return false;
    }

    public readonly MoveIdea Move;
    public readonly FaceIdea Face;
    public bool HasTractor;
    public float TractorRange;
    public LootBehavior.LootTarget Target = new();

    protected override void Destruct()
    {
        Target.Delete();
        Face.Delete();
        Move.Delete();
        base.Destruct();
    }

    public LootBehavior(SpaceObject owner, BehaviorManager manager, PilotState pilot) : base(owner, manager, pilot)
    {
        Target.Clear();
        Move = new(owner, pilot, manager);
        Face = new(owner, pilot, manager);
        HasTractor = false;
        TractorRange = 0.0f;

        ushort id = SubObjectIds.None;
        if (Pilot.RequiredShip.FindEquipment(new Span<ushort>(ref id), 1, EquipType.Tractor) == ObjectResult.Ok)
        {
            HasTractor = true;
            EquipmentValue range = new EquipmentValue();
            if (Pilot.RequiredShip.GetEquipmentValue(ref range, id, EquipmentValueType.Range, 0.0f) == ObjectResult.Ok)
            {
                TractorRange = (float)(range.AsFloat * 0.75);
            }
        }
    }

    public override void Activate()
    {
        base.Activate();
    }

    public override void Deactivate()
    {
        Target.Clear();
        Move.Stop();
        Face.Stop();
        Pilot.Tractor.Stop();
        base.Deactivate();
    }

    public override EvaluateResult Evaluate()
    {
        if (HasTractor && Pilot.Targets.Mode == CombatState.NoTarget)
        {
            if (Target.Object.Get() == null)
            {
                FindLoot(Target);
            }
            if (Target.Object.Get() != null)
            {
                return EvaluateResult.Required;
            }
        }
        return EvaluateResult.Refused;
    }

    public bool IsFree(SpaceObject candidate)
    {
        if (candidate.RequireCommonObject<Loot>().Units <= 1)
        {
            ScanList? list = null;
            Pilot.Surroundings.GetScanList(ref list, ObjectTypeSet.Ships);
            if (list == null)
            {
                return false;
            }
            for (int shipIndex = 0; shipIndex < list.Count; shipIndex++)
            {
                SpaceObject other = RequireListed(list, shipIndex);
                if (other == Pilot.Ship.Get())
                {
                    continue;
                }
                ObjectType type = ObjectType.None;
                other.QueryObjectType(ref type);
                if (!type.IsShip)
                {
                    continue;
                }
                if (Ship.Cast(other.GetCommonObject()) is Ship ship)
                {
                    BehaviorManager? manager = ship.GetBehaviorInterface();
                    if (manager != null && manager.CurrentBehavior == BehaviorType.Loot &&
                        candidate == ((LootBehavior)manager[BehaviorType.Loot]).Target.Object.Get())
                    {
                        return false;
                    }
                }
            }
        }
        return true;
    }

    public bool HasRoom()
    {
        Ship ship = Pilot.RequiredShip.RequireCommonObject<Ship>();
        Archetype.Ship archetype = ship.ShipArchetype();
        float room = 0.0f;
        if (archetype.HoldSize > 0.0)
        {
            room = ship.GetCargoHoldRemaining() / archetype.HoldSize;
        }
        return room > 0.2;
    }

    public void FindLoot(LootBehavior.LootTarget found)
    {
        if (Pilot.Personality.Job.LootPreference == LootPreference.None)
        {
            return;
        }
        if (!HasRoom())
        {
            return;
        }

        ref readonly Vector shipPosition = ref Pilot.OwnShip.GetTransform().Translation;
        SpaceObject? nearest = null;
        float nearestDistance = 3.402823466e+38f;
        ScanList? list = null;
        Pilot.Surroundings.GetScanList(ref list, [ObjectType.Loot]);
        if (list == null)
        {
            return;
        }

        for (int lootIndex = 0; lootIndex < list.Count; lootIndex++)
        {
            SpaceObject candidate = RequireListed(list, lootIndex);
            ObjectType type = ObjectType.None;
            candidate.QueryObjectType(ref type);
            if (type != ObjectType.Loot)
            {
                continue;
            }

            Loot lootObject = candidate.RequireCommonObject<Loot>();
            if (!lootObject.CanAiTractor())
            {
                continue;
            }
            Archetype.ClassType kind = lootObject.RequiredContents.GetClassType();
            if (kind == Archetype.ClassType.Commodity)
            {
                if (!Pilot.Personality.Job.LootPreference.Commodities)
                {
                    continue;
                }
                if (Pilot.Personality.Job.WantedCargoCount > 0 && !IsWanted(lootObject.RequiredContents.GetId()))
                {
                    continue;
                }
            }
            else if ((kind == Archetype.ClassType.RepairKit || kind == Archetype.ClassType.ShieldBattery) &&
                !Pilot.Personality.Job.LootPreference.Potions)
            {
                continue;
            }

            if (lootObject.Units == 0)
            {
                continue;
            }
            if (!IsFree(candidate))
            {
                continue;
            }

            Vector offset = candidate.GetTransform().Translation - shipPosition;
            float distanceSquared = offset.MagnitudeSquared();
            float distance = distanceSquared * FastMath.InverseSquareRoot(distanceSquared);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = candidate;
            }
        }
        found.Object.Set(nearest);
    }

    public override BehaviorStatus Update()
    {
        SpaceObject? lootItem = Target.Object.Get();
        if (lootItem == null)
        {
            return Result = BehaviorStatus.Finished;
        }
        if (!HasRoom())
        {
            Target.Clear();
            return Result = BehaviorStatus.Finished;
        }

        if (!Pilot.OwnShip.GetObjectType().IsFighterOrFreighter)
        {
            Vector offset = Pilot.RequiredShip.GetPosition() - lootItem.GetPosition();
            float distanceSquared = offset.MagnitudeSquared();
            if (distanceSquared * FastMath.InverseSquareRoot(distanceSquared) < TractorRange)
            {
                Move.Stop();
                if (!Pilot.Tractor.TractorIn(lootItem) && !Pilot.Tractor.IsPulling())
                {
                    Target.Clear();
                    return Result = BehaviorStatus.Finished;
                }
            }
            else
            {
                Target.Clear();
                return Result = BehaviorStatus.Finished;
            }
        }
        else
        {
            Move.SetTarget(lootItem);
            Move.ArriveDistance = TractorRange;
            if (Move.Update(DeltaTime) == IdeaStatus.Done)
            {
                Move.Stop();
                Face.FaceObject(lootItem);
                if (Face.Update(DeltaTime) == IdeaStatus.Done && !Pilot.Tractor.TractorIn(lootItem) && !Pilot.Tractor.IsPulling())
                {
                    Target.Clear();
                    return Result = BehaviorStatus.Finished;
                }
            }
            else
            {
                Face.FaceObject(lootItem);
                Face.Update(DeltaTime);
            }
        }
        return Result = BehaviorStatus.Running;
    }

    public override bool SetDirective(ShipAi.Operation directive)
    {
        ShipAi.TractorBeamDirective tractor = (ShipAi.TractorBeamDirective)directive;
        Target.Object.Set(Pilot.Surroundings.Find(tractor.Target));
        if (Target.Object.Get() != null)
        {
            Directed = true;
            return true;
        }
        Directed = false;
        return false;
    }

    private static SpaceObject RequireListed(ScanList list, int index) =>
        list.Objects[index].Get() ?? throw new InvalidOperationException("A scanned object is gone.");
}
