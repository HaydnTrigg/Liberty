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

    public bool IsWanted(uint good)
    {
        for (int goodIndex = 0; goodIndex < Pilot.Personality.Job.WantedGoodCount; goodIndex++)
        {
            if (Pilot.Personality.Job.WantedGoods[goodIndex] == good)
            {
                return true;
            }
        }
        return false;
    }

    public MoveIdea Move = new();
    public FaceIdea Face = new();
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

    public LootBehavior() : base()
    {
        Target.Clear();
    }

    public override bool Initialize(SpaceObject? ship, BehaviorManager? manager, PilotState? pilotState)
    {
        bool initialized = base.Initialize(ship, manager, pilotState);
        if (initialized)
        {
            Move.Initialize(Owner, Pilot, manager);
            Face.Initialize(Owner, Pilot, manager);
        }
        Target.Clear();
        HasTractor = false;
        TractorRange = 0.0f;

        ushort id = SubObjectIds.None;
        if (initialized && Pilot.Ship.Get().FindEquipment(new global::System.Span<ushort>(ref id), 1, EquipType.Tractor) == 0)
        {
            HasTractor = true;
            EquipmentValue range = new EquipmentValue();
            if (Pilot.Ship.Get().GetEquipmentValue(range, id, EquipmentValueType.Range, 0.0f) == 0)
            {
                TractorRange = (float)(range.AsFloat * 0.75);
            }
        }
        return initialized;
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

    public override int Evaluate()
    {
        if (HasTractor && Pilot.Targets.Mode == 2)
        {
            if (Target.Object.Get() == null)
            {
                FindLoot(Target);
            }
            if (Target.Object.Get() != null)
            {
                return 0;
            }
        }
        return 2;
    }

    public bool IsFree(SpaceObject? candidate)
    {
        if (Loot.Cast(candidate.GetCommonObject()).GetUnits() <= 1)
        {
            ScanList? list = null;
            Pilot.Surroundings.GetScanList(ref list, ObjectType.Ships);
            if (list == null)
            {
                return false;
            }
            for (int shipIndex = 0; shipIndex < list.Count; shipIndex++)
            {
                SpaceObject? other = list.Objects[shipIndex].Get();
                if (other == Pilot.Ship.Get())
                {
                    continue;
                }
                ObjectType type = ObjectType.None;
                other.QueryObjectType(ref type);
                if ((type & ObjectType.Ships) == 0)
                {
                    continue;
                }
                if (Ship.Cast(other.GetCommonObject()) is Ship ship)
                {
                    BehaviorManager? manager = ship.GetBehaviorInterface();
                    if (manager != null && manager.CurrentBehavior == 16 &&
                        candidate == ((LootBehavior)manager.Behaviors[16]).Target.Object.Get())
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
        Ship? ship = Ship.Cast(Pilot.Ship.Get().GetCommonObject());
        Archetype.Ship? archetype = ship.ShipArchetype();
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
        Pilot.Surroundings.GetScanList(ref list, ObjectType.Loot);
        if (list == null)
        {
            return;
        }

        for (int lootIndex = 0; lootIndex < list.Count; lootIndex++)
        {
            SpaceObject? candidate = list.Objects[lootIndex].Get();
            ObjectType type = ObjectType.None;
            candidate.QueryObjectType(ref type);
            if ((type & ObjectType.Loot) == 0)
            {
                continue;
            }

            Loot? lootObject = Loot.Cast(candidate.GetCommonObject());
            if (!lootObject.CanAiTractor())
            {
                continue;
            }
            Archetype.ClassType kind = lootObject.ContentsArchetype().GetClassType();
            if (kind == Archetype.ClassType.Commodity)
            {
                if ((Pilot.Personality.Job.LootPreference & LootPreference.Commodities) == 0)
                {
                    continue;
                }
                if (Pilot.Personality.Job.WantedGoodCount > 0)
                {
                    uint good = 0;
                    if (candidate.GetGoodId(ref good) == 0 && !IsWanted(good))
                    {
                        continue;
                    }
                }
            }
            else if ((kind == Archetype.ClassType.RepairKit || kind == Archetype.ClassType.ShieldBattery) &&
                (Pilot.Personality.Job.LootPreference & LootPreference.Potions) == 0)
            {
                continue;
            }

            if (lootObject.GetUnits() == 0)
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

    public override int Update()
    {
        if (Owner == null)
        {
            return Result = 3;
        }

        SpaceObject? lootItem = Target.Object.Get();
        if (lootItem == null)
        {
            return Result = 2;
        }
        if (!HasRoom())
        {
            Target.Clear();
            return Result = 2;
        }

        if ((Pilot.OwnShip.GetObjectType() & (ObjectType.Fighter | ObjectType.Freighter)) == 0)
        {
            Vector offset = Pilot.Ship.Get().GetPosition() - lootItem.GetPosition();
            float distanceSquared = offset.MagnitudeSquared();
            if (distanceSquared * FastMath.InverseSquareRoot(distanceSquared) < TractorRange)
            {
                Move.Stop();
                if (Pilot.Tractor.TractorIn(lootItem))
                {
                    Target.Clear();
                    return Result = 2;
                }
            }
            else
            {
                Target.Clear();
                return Result = 2;
            }
        }
        else
        {
            Move.SetTarget(lootItem);
            Move.SetArriveDistance(TractorRange);
            if (Move.Update(DeltaTime) == 1)
            {
                Move.Stop();
                Face.FaceObject(lootItem);
                if (Face.Update(DeltaTime) == 1 && Pilot.Tractor.TractorIn(lootItem))
                {
                    Target.Clear();
                    return Result = 2;
                }
            }
            else
            {
                Face.FaceObject(lootItem);
                Face.Update(DeltaTime);
            }
        }
        return Result = 1;
    }

    public override bool SetDirective(ShipAi.Operation? directive)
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
}
