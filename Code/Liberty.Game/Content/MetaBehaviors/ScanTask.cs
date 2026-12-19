using System;
using System.Collections.Generic;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Comms;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public class ScanTask : BehaviorTask
{
    public ScanTask(NpcShip? owner) : base(owner)
    {
        ScanRange = -1;
        CargoCount = -1;
        LootTimer = -1.0f;
        Enabled = true;
        Announce = true;
        SetOwnerOwn(owner);
    }

    public void ReleaseTarget()
    {
        if (Target != ObjectId.None)
        {
            NpcDirectives? ship = RequiredOwner.RequiredSystem.FindShip(Target);
            if (ship != null)
            {
                ship.BeingScanned = false;
            }
            Target = ObjectId.None;
        }
    }

    public void SendScanEvent(GcsEventKind kind, ObjectId other)
    {
        GcsScanEvent @event = new GcsScanEvent(RequiredOwner.GetSystem(), kind, RequiredOwner.GetId(), Target, other);
        Scanner = RequiredOwner.GetId();
        ContentModule.Current._gcsManager.Handle(@event);
    }

    public DirectiveList Directives = new();
    public ScanState State;
    public int ScanRange;
    public int CargoCount;
    public ObjectId Target;
    public ObjectId Scanner;
    public GoodId Good;
    public EquipmentItem? Cargo;
    public VectorSet<ObjectId> CheckedShips = new();
    public VectorSet<ObjectId> Loot = new();
    public Dictionary<ObjectId, uint> LootUnits = [];
    public int Received;
    public float DemandAge;
    public float ProgressAt;
    public float Elapsed;
    public float ScanChance;
    public float LootTimer;
    public bool Enabled;
    public bool Announce;

    public new ScanTask Clone()
    {
        return new ScanTask(this);
    }

    protected ScanTask(ScanTask other) : base(other.Owner)
    {
        Directives.CopyFrom(other.Directives);
        State = other.State;
        ScanRange = other.ScanRange;
        CargoCount = other.CargoCount;
        Target = other.Target;
        Scanner = other.Scanner;
        Good = other.Good;
        Cargo = other.Cargo;
        Elapsed = other.Elapsed;
        Received = other.Received;
        DemandAge = other.DemandAge;
        ProgressAt = other.ProgressAt;
        ScanChance = other.ScanChance;
        LootTimer = -1.0f;
        Enabled = other.Enabled;
        Announce = other.Announce;
    }

    protected override void Destruct()
    {
        ReleaseTarget();
        Directives.Clear();
        base.Destruct();
    }

    public override BehaviorTask CloneTask()
    {
        return Clone();
    }

    public BehaviorTaskStatus GetStatus()
    {
        switch (State)
        {
            case ScanState.Off:
                return BehaviorTaskStatus.Unavailable;

            case ScanState.Searching:
                return BehaviorTaskStatus.Idle;
        }
        return BehaviorTaskStatus.Running;
    }

    public void SetEnabled(bool enabled)
    {
        this.Enabled = enabled;
    }

    public void Cancel()
    {
        ReleaseTarget();
        if (State == ScanState.CargoHoldFull && Owner != null)
        {
            ShipAi.ClearForcedTargets(Owner.GetId());
        }
        Loot.Clear();
        LootUnits.Clear();
        Received = 0;
        DemandAge = 0.0f;
        ProgressAt = 0.0f;
        Directives.Clear();
        if (State != ScanState.Off)
        {
            State = ScanState.Searching;
        }
        LootTimer = -1.0f;
    }

    public bool CheckTargetLost()
    {
        NpcDirectives? ship = RequiredOwner.RequiredSystem.FindShip(Target);
        if (ship == null || ship.InTradeLane())
        {
            Cancel();
            return true;
        }
        return false;
    }

    public override void SetOwner(NpcShip? owner)
    {
        SetOwnerOwn(owner);
    }

    private void SetOwnerOwn(NpcShip? owner)
    {
        if (owner == null)
        {
            Cancel();
        }

        this.Owner = owner;
        if (owner == null)
        {
            State = ScanState.Off;
            return;
        }

        FactionProperties properties = FactionProperties.Require(owner.RequiredReputation.GetAffiliation());
        if (properties.Scan.Cargo.Count != 0 && SpaceObjects.GetScannerRange(owner.GetId(), ref ScanRange) &&
            ScanRange > MaxScanRange)
        {
            ScanRange = MaxScanRange;
            Announce = properties.Scan.Announce;

            ShipAi.Personality personality = owner.GetPersonality();
            if (personality.Job.ScanChance != ShipAi.Personality.ScanChanceDefault)
            {
                ScanChance = personality.Job.ScanChance;
            }
            else
            {
                ScanChance = properties.Scan.Chance;
            }

            if (State == ScanState.Off)
            {
                State = ScanState.Searching;
            }
        }
        else
        {
            if (State != ScanState.Off)
            {
                Cancel();
            }
            State = ScanState.Off;
        }
    }

    public bool FindTarget()
    {
        if (ContentModule.Current._scanClamp)
        {
            return false;
        }

        uint count = 0;
        SystemInfo system = RequiredOwner.RequiredSystem;
        const int MaxObjects = 16;
        Span<ObjectId> ships = stackalloc ObjectId[MaxObjects];

        StarSystems.ScanObjects(system.GetId(), ships, MaxObjects, RequiredOwner.GetPosition(), 2500.0f, ObjectTypeSet.Ships, ref count);
        for (uint shipIndex = 0; shipIndex < count; shipIndex++)
        {
            ObjectId ship = ships[(int)shipIndex];
            if (CheckedShips.Contains(ship) || RequiredOwner.GetId() == ship)
            {
                continue;
            }

            NpcDirectives? npc = system.FindShip(ship);
            if (npc == null)
            {
                continue;
            }

            List<NpcDirectives> group = NpcGroups.CollectFollowers(npc.Leader);
            if (group.Count == 0)
            {
                group.Add(npc);
            }

            npc = group[0];
            if (npc.BeingScanned || npc.InTradeLane())
            {
                continue;
            }

            ship = npc.Id;
            foreach (NpcDirectives member in group)
            {
                CheckedShips.AddUnique(member.Id);
            }

            int reputation = 0;
            if (!SpaceObjects.GetReputation(ship, ref reputation))
            {
                continue;
            }

            float attitude = 0;
            Reputations.GetAttitude(RequiredOwner.RequiredReputation.GetReputation(), reputation, ref attitude);

            float minimumAttitude = ReputationScale.Hostile;
            float maximumAttitude = ReputationScale.Friendly;
            if (ContentPlayer.FindByShip(ship) != null)
            {
                maximumAttitude = FactionProperties.Require(RequiredOwner.RequiredReputation.GetAffiliation()).Legality == FactionLegality.Unlawful ? ReputationScale.NeutralMaximum : ReputationScale.FriendlyMaximum;
            }

            if (attitude >= minimumAttitude && attitude <= maximumAttitude && GameRandom.Chance(ScanChance))
            {
                npc.BeingScanned = true;
                Target = npc.GetId();
                break;
            }
        }

        return Target != ObjectId.None;
    }

    public void Follow(ObjectId ship, DirectiveList directives)
    {
        NpcDirective.CreateWithPriority(NpcDirectiveType.TractorBeam, out NpcTractorBeamDirective tractor, ShipAi.DirectivePriority.HoldFire);
        tractor.SetTarget(ship);
        directives.Add(tractor);
    }

    public void Attack(ObjectId ship, DirectiveList directives)
    {
        NpcDirective.CreateWithPriority(NpcDirectiveType.GotoShip, out NpcGotoDirective gotoDirective, ShipAi.DirectivePriority.HoldFire);
        gotoDirective.SetTarget(ship, 50.0f, AttackRange);
        directives.Add(gotoDirective);
        ShipAi.SubmitForcedTarget(RequiredOwner.GetId(), ship);
    }

    public BehaviorTaskStatus HandleEvent(ControllerMessage message)
    {
        switch (message)
        {
            case CommCompleteMessage comm:
            {
                if (comm.Sender == Scanner && comm.Receiver == Target)
                {
                    if (State == ScanState.ReportingCargo)
                    {
                        ShipAi.GetScanResponse(RequiredOwner.Id, Target, Good);
                        State = ScanState.AwaitingResponse;
                    }
                    else if (State == ScanState.Announcing)
                    {
                        State = ScanState.Reapproaching;
                    }
                }
                break;
            }

            case HeartbeatMessage heartbeat:
            {
                if (State >= ScanState.ReportingCargo && State <= ScanState.CargoHoldFull)
                {
                    DemandAge += heartbeat.Seconds;
                }
                bool stop = true;
                for (;;)
                {
                    switch (State)
                    {
                        case ScanState.Searching:
                            if (!Enabled)
                            {
                                break;
                            }

                            if (CheckedShips.Count == 0)
                            {
                                List<NpcDirectives> group = NpcGroups.CollectFollowers(RequiredOwner.Leader);
                                foreach (NpcDirectives member in group)
                                {
                                    CheckedShips.AddUnique(member.Id);
                                }
                            }

                            if (FindTarget())
                            {
                                State = ScanState.Approaching;
                                stop = false;

                                NpcDirective.CreateWithPriority(NpcDirectiveType.Trail, out NpcTrailDirective trail, ShipAi.DirectivePriority.MayFight);
                                trail.SetTarget(Target, (float)ScanRange);
                                Directives.Add(trail);
                                continue;
                            }
                            stop = true;
                            break;

                        case ScanState.Approaching:
                        case ScanState.Reapproaching:
                        {
                            Vector position = default;
                            Matrix3 orientation = default;
                            SpaceObjects.GetLocation(Target, ref position, ref orientation);

                            Vector delta = RequiredOwner.GetPosition() - position;
                            float distance = (float)Math.Sqrt(delta.Y * delta.Y + delta.Z * delta.Z + delta.X * delta.X);
                            if (distance < ScanRange)
                            {
                                State = State == ScanState.Approaching ? ScanState.InRange : ScanState.Scanning;
                                stop = false;
                                continue;
                            }
                            stop = true;
                            break;
                        }

                        case ScanState.InRange:
                            if (!Announce)
                            {
                                State = ScanState.Reapproaching;
                                stop = false;
                                continue;
                            }
                            TestHooks.RaiseShipHailed(Target);
                            SendScanEvent(GcsEventKind.ScanAnnounced, ObjectId.None);
                            State = ScanState.Announcing;
                            stop = true;
                            break;

                        case ScanState.Scanning:
                        {
                            if (CheckTargetLost())
                            {
                                stop = true;
                                break;
                            }

                            SpaceObjects.EquipmentScanInfo info = new();
                            info.Target = Target;
                            info.Type = EquipmentRequest.EquipmentScan;
                            info.Activate = true;
                            SpaceObjects.ActivateEquipment(RequiredOwner.GetId(), info);

                            FactionProperties properties = FactionProperties.Require(RequiredOwner.RequiredReputation.GetAffiliation());
                            Cargo = null;
                            int level = 0;
                            float space = -1.0f;
                            foreach (ScanCargo wanted in properties.Scan.Cargo)
                            {
                                EquipmentItem? description = info.Cargo.NextOfArchetype(wanted.Archetype, null);
                                if (description != null)
                                {
                                    float occupied = description.GetCargoSpaceOccupied();
                                    if (wanted.Level > level || (wanted.Level == level && occupied > space))
                                    {
                                        space = occupied;
                                        level = wanted.Level;
                                        Cargo = description;
                                    }
                                }
                            }

                            if (Cargo == null)
                            {
                                if (Announce)
                                {
                                    SendScanEvent(GcsEventKind.ScanNothingFound, ObjectId.None);
                                }
                                Cancel();
                                stop = true;
                                info.Delete();
                                break;
                            }

                            GameApi.TranslateArchetypeToGood(Cargo.GetArchetypeId(), ref Good);
                            CargoCount = Cargo.GetCount();

                            if (ContentPlayer.FindByShip(Target) == null)
                            {
                                ShipAi.ScanResponse response = ShipAi.ScanResponse.PlayerTold;
                                if (!Cargo.Temporary)
                                {
                                    GcsScanEvent found = new GcsScanEvent(RequiredOwner.GetSystem(), GcsEventKind.ScanCargoFound, RequiredOwner.GetId());
                                    found.Target = Target;
                                    Scanner = RequiredOwner.GetId();
                                    ContentModule.Current._gcsManager.Handle(found);
                                    response = ShipAi.GetScanResponse(RequiredOwner.GetId(), Target, Good);
                                }

                                stop = false;
                                if (response == ShipAi.ScanResponse.Comply)
                                {
                                    SpaceObjects.JettisonEquipment(Target, Cargo.GetId(), CargoCount);
                                    State = ScanState.CargoDropped;
                                }
                                else if (response > ShipAi.ScanResponse.Comply && response < ShipAi.ScanResponse.PlayerTold)
                                {
                                    SendScanEvent(GcsEventKind.ScanRefused, ObjectId.None);
                                    State = ScanState.Angry;
                                }
                                else
                                {
                                    if (Announce)
                                    {
                                        SendScanEvent(GcsEventKind.ScanNothingFound, ObjectId.None);
                                    }
                                    Cancel();
                                    stop = true;
                                }
                            }
                            else if (Cargo.Temporary)
                            {
                                State = ScanState.Angry;
                            }
                            else
                            {
                                Elapsed = 0.0f;
                                DemandAge = 0.0f;
                                ProgressAt = 0.0f;
                                Received = 0;
                                GcsScanEvent found = new GcsScanEvent(RequiredOwner.GetSystem(), GcsEventKind.ScanCargoFound, RequiredOwner.GetId());
                                found.Target = Target;
                                Scanner = RequiredOwner.GetId();
                                ContentModule.Current._gcsManager.Handle(found);
                                State = ScanState.ReportingCargo;
                                stop = true;
                            }
                            info.Delete();
                            break;
                        }

                        case ScanState.AwaitingResponse:
                            Elapsed += heartbeat.Seconds;
                            if (ResponseExpired())
                            {
                                State = ScanState.Angry;
                                stop = false;
                                continue;
                            }
                            stop = true;
                            break;

                        case ScanState.CargoDropped:
                            if (CheckTargetLost())
                            {
                                stop = true;
                                break;
                            }
                            SendScanEvent(GcsEventKind.ScanCargoDropped, ObjectId.None);
                            State = ScanState.Collecting;
                            stop = true;
                            break;

                        case ScanState.Collecting:
                        case ScanState.CargoHoldFull:
                            Elapsed += heartbeat.Seconds;
                            if (ResponseExpired() && ((LootTimer < 0.0f && Loot.Count == 0) || Elapsed - ProgressAt >= ScanStallTime))
                            {
                                if (Satisfied())
                                {
                                    Resolve(true);
                                }
                                else
                                {
                                    State = ScanState.Angry;
                                    stop = false;
                                    continue;
                                }
                                stop = true;
                                break;
                            }
                            if (LootTimer > 0.0f)
                            {
                                LootTimer -= heartbeat.Seconds;
                                if (LootTimer <= 0.0f)
                                {
                                    LootTimer = -1.0f;
                                    if (Loot.Count != 0)
                                    {
                                        if (State == ScanState.Collecting)
                                        {
                                            Follow(Loot[0], Directives);
                                        }
                                        else
                                        {
                                            Attack(Loot[0], Directives);
                                        }
                                    }
                                }
                            }
                            break;

                        case ScanState.Angry:
                            if (CheckTargetLost())
                            {
                                stop = true;
                                break;
                            }
                            SendScanEvent(GcsEventKind.ScanAngry, ObjectId.None);
                            ShipAttitudes.SetShipAttitude(RequiredOwner.RequiredSystem, RequiredOwner.GetId(), Target, true, true, ReputationScale.HostileMaximum);
                            Resolve(false);
                            stop = true;
                            break;
                    }

                    if (stop)
                    {
                        break;
                    }
                }
                break;
            }

            case JettisonMessage jettison:
            {
                if (State < ScanState.ReportingCargo || State > ScanState.CargoHoldFull || CheckTargetLost())
                {
                    break;
                }

                if (Target != ObjectId.None && jettison.Ship == Target && ContentPlayer.FindByShip(Target) != null && Good == jettison.Good &&
                    (State == ScanState.ReportingCargo || State == ScanState.AwaitingResponse))
                {
                    State = ScanState.CargoDropped;
                    HandleEvent(new HeartbeatMessage());
                }
                break;
            }

            case CombatStateMessage combat:
            {
                if (combat.Sender == RequiredOwner.Id && combat.Type == CombatState.Attacking && State >= ScanState.Approaching && State <= ScanState.ReportingCargo)
                {
                    Cancel();
                }
                break;
            }

            case SystemExitMessage exit:
                if (State != ScanState.Searching && State != ScanState.Off)
                {
                    ContentPlayer? player = ContentPlayer.Find(exit.Client);
                    if (player != null && player.Ship != null && player.GetShipId() == Target)
                    {
                        Cancel();
                    }
                }
                break;

            case ObjectDestroyedMessage destroyed:
            {
                if (State == ScanState.Searching || State == ScanState.Off)
                {
                    break;
                }

                if (destroyed.Object == Target)
                {
                    Cancel();
                }
                else if (Loot.Contains(destroyed.Object))
                {
                    Loot.Remove(destroyed.Object);
                    LootUnits.Remove(destroyed.Object, out uint units);
                    ProgressAt = Elapsed;
                    bool byGroup = destroyed.Killer != ObjectId.None && ShipAttitudes.IsInGroup(RequiredOwner, destroyed.Killer);
                    if (destroyed.Killer != Target)
                    {
                        Received += (int)units;
                    }
                    if (Satisfied())
                    {
                        Resolve(true);
                        break;
                    }
                    if ((State == ScanState.Collecting || State == ScanState.CargoHoldFull) && Loot.Count != 0 && LootTimer < 0.0f)
                    {
                        LootTimer = ScanLootDelay;
                    }

                    if (destroyed.Killer != ObjectId.None && !byGroup)
                    {
                        DestroyType type = destroyed.Type;
                        if (type >= DestroyType.Vanish && type <= DestroyType.Tractored)
                        {
                            SendScanEvent(GcsEventKind.ScanCargoLost, destroyed.Killer);
                        }
                    }
                }
                break;
            }

            case TractoredMessage tractored:
            {
                if ((State != ScanState.Collecting && State != ScanState.CargoHoldFull) || !Loot.Contains(tractored.Loot))
                {
                    break;
                }

                if (tractored.Ship == RequiredOwner.Id)
                {
                    ProgressAt = Elapsed;
                    if (tractored.Good == Good)
                    {
                        Received += (int)tractored.Count;
                        if (LootUnits.TryGetValue(tractored.Loot, out uint left))
                        {
                            LootUnits[tractored.Loot] = left > tractored.Count ? left - tractored.Count : 0;
                        }
                    }
                    if (State == ScanState.Collecting &&
                        (float)RequiredOwner.GetCargoOccupied() / RequiredOwner.GetCargoHoldSize() > ScanCargoFull)
                    {
                        State = ScanState.CargoHoldFull;
                    }
                    if (Satisfied())
                    {
                        Resolve(true);
                    }
                    else if (State == ScanState.CargoHoldFull && Loot.Count != 0 && LootTimer < 0.0f)
                    {
                        LootTimer = ScanLootDelay;
                    }
                    break;
                }

                if (!ShipAttitudes.IsInGroup(RequiredOwner, tractored.Ship))
                {
                    SendScanEvent(GcsEventKind.ScanCargoLost, tractored.Ship);
                }
                break;
            }

            case LootCreatedMessage created:
            {
                if ((State == ScanState.Collecting || State == ScanState.CargoHoldFull) && created.Owner == Target && created.Good == Good &&
                    !ResponseExpired())
                {
                    Loot.AddUnique(created.Id);
                    LootUnits[created.Id] = created.Units;
                    if (State == ScanState.Collecting)
                    {
                        float occupied = (float)RequiredOwner.GetCargoOccupied();
                        if (occupied / RequiredOwner.GetCargoHoldSize() > ScanCargoFull)
                        {
                            State = ScanState.CargoHoldFull;
                        }
                        else if (Loot.Count == 1 && LootTimer < 0.0f)
                        {
                            LootTimer = ScanLootDelay;
                        }
                    }
                    if (State == ScanState.CargoHoldFull && LootTimer < 0.0f)
                    {
                        LootTimer = ScanLootDelay;
                    }
                    if (Satisfied())
                    {
                        Resolve(true);
                    }
                }
                break;
            }
        }

        return GetStatus();
    }

    private bool ResponseExpired()
    {
        return FloatToInt(Elapsed) >= ScanResponseTime;
    }

    private int DecayAllowance()
    {
        if (Archetype.GetEquipment(GoodList.GetArchetypeId(Good)) is not Archetype.Commodity commodity || commodity.GetDecayPerSecond() <= 0.0f)
        {
            return 0;
        }
        return (int)Math.Ceiling(DemandAge * commodity.GetDecayPerSecond() / commodity.HitPoints) + 1;
    }

    private bool Satisfied()
    {
        return State >= ScanState.ReportingCargo && State <= ScanState.CargoHoldFull &&
            Received >= Math.Max(1, CargoCount - DecayAllowance());
    }

    private void Resolve(bool satisfied)
    {
        TestHooks.RaiseScanResolved(Target, satisfied);
        Cancel();
    }

    public override BehaviorTaskStatus Update(DirectiveList directives)
    {
        directives.CopyFrom(this.Directives);
        this.Directives.Clear();
        return GetStatus();
    }

    internal const int MaxScanRange = 500;
    internal const float ScanLootDelay = 3.1f;
    internal const float ScanResponseTime = 20.0f;
    internal const float ScanCargoFull = 0.7f;
    internal const float ScanStallTime = 120.0f;
    internal const float AttackRange = -1.0f;
}
