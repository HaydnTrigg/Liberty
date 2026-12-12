using System.Collections.Generic;
using Liberty.Game.Content.Comms;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MetaBehaviors;

public class ScanTask : BehaviorTask
{
    public ScanTask(NpcShip? owner) : base(owner)
    {
        State = 0;
        ScanRange = -1;
        CargoCount = -1;
        Target = 0;
        Scanner = 0;
        Good = 0;
        Cargo = null;
        Elapsed = 0.0f;
        LootTimer = -1.0f;
        Enabled = true;
        Announce = true;
        SetOwnerOwn(owner);
    }

    public void ReleaseTarget()
    {
        if (Target != 0)
        {
            NpcDirectives? ship = Owner.GetSystem().FindShip(Target);
            if (ship != null)
            {
                ship.BeingScanned = false;
            }
            Target = 0;
        }
    }

    public void SendScanEvent(int kind, uint other)
    {
        GcsScanEvent @event = new GcsScanEvent(Owner.GetSystem(), kind, Owner.GetId(), Target, other);
        Scanner = Owner.GetId();
        ContentModule.Current._gcsManager.Handle(@event);
    }

    public DirectiveList Directives = new();
    public int State;
    public int ScanRange;
    public int CargoCount;
    public uint Target;
    public uint Scanner;
    public uint Good;
    public EquipmentItem? Cargo;
    public VectorSet<uint> CheckedShips = new();
    public VectorSet<uint> Loot = new();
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

    public override BehaviorTask? CloneTask()
    {
        return Clone();
    }

    public int GetStatus()
    {
        switch (State)
        {
            case 0:
                return 2;

            case 1:
                return 0;
        }
        return 1;
    }

    public void SetEnabled(bool enabled)
    {
        this.Enabled = enabled;
    }

    public void Cancel()
    {
        ReleaseTarget();
        Loot.Clear();
        Directives.Clear();
        if (State != 0)
        {
            State = 1;
        }
        LootTimer = -1.0f;
    }

    public bool CheckTargetLost()
    {
        NpcDirectives? ship = Owner.GetSystem().FindShip(Target);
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
            State = 0;
            return;
        }

        FactionProperties? properties = FactionProperties.Find(owner.Reputation.GetAffiliation());
        if (properties.Scan.Cargo.Count != 0 && SpaceObjects.GetScannerRange(owner.GetId(), ref ScanRange) &&
            ScanRange > 500)
        {
            ScanRange = 500;
            Announce = properties.Scan.Announce;

            ShipAi.Personality? personality = owner.GetPersonality();
            if (personality.Job.ScanChance != ShipAi.Personality.ScanChanceDefault)
            {
                ScanChance = personality.Job.ScanChance;
            }
            else
            {
                ScanChance = properties.Scan.Chance;
            }

            if (State == 0)
            {
                State = 1;
            }
        }
        else
        {
            if (State != 0)
            {
                Cancel();
            }
            State = 0;
        }
    }

    public bool FindTarget()
    {
        if (ContentModule.Current._scanClamp)
        {
            return false;
        }

        uint count = 0;
        SystemInfo? system = Owner.GetSystem();
        global::System.Span<uint> ships = stackalloc uint[16];

        StarSystems.ScanObjects(system.GetId(), ships, 16, Owner.GetPosition(), 2500.0f, ObjectType.Ships, ref count);
        for (uint shipIndex = 0; shipIndex < count; shipIndex++)
        {
            uint ship = ships[(int)shipIndex];
            if (CheckedShips.Contains(ship) || Owner.GetId() == ship)
            {
                continue;
            }

            NpcDirectives? npc = system.FindShip(ship);
            if (npc == null)
            {
                continue;
            }

            List<NpcDirectives?> group = NpcGroups.CollectFollowers(npc.Leader);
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
            foreach (NpcDirectives? member in group)
            {
                CheckedShips.AddUnique(member.Id);
            }

            int reputation = 0;
            if (!SpaceObjects.GetReputation(ship, ref reputation))
            {
                continue;
            }

            float attitude = 0;
            Reputations.GetAttitude(Owner.Reputation.GetReputation(), reputation, ref attitude);

            float minimumAttitude = ReputationScale.Hostile;
            float maximumAttitude = ReputationScale.Friendly;
            if (ContentPlayer.FindByShip(ship) != null)
            {
                maximumAttitude = FactionProperties.Find(Owner.Reputation.GetAffiliation()).Legality == 2 ? ReputationScale.NeutralMaximum : ReputationScale.FriendlyMaximum;
            }

            if (attitude >= minimumAttitude && attitude <= maximumAttitude && GameRandom.Chance(ScanChance))
            {
                npc.BeingScanned = true;
                Target = npc.GetId();
                break;
            }
        }

        return Target != 0;
    }

    public void Follow(uint ship, DirectiveList directives)
    {
        NpcDirective.CreateWithPriority(NpcDirectiveType.TractorBeam, out NpcTractorBeamDirective tractor, 0);
        tractor.SetTarget(ship);
        directives.Add(tractor);
    }

    public void Attack(uint ship, DirectiveList directives)
    {
        NpcDirective.CreateWithPriority(NpcDirectiveType.GotoShip, out NpcGotoDirective gotoDirective, 0);
        gotoDirective.SetTarget(ship, 50.0f, AttackRange);
        directives.Add(gotoDirective);
        ShipAi.SubmitForcedTarget(Owner.GetId(), ship);
    }

    public int HandleEvent(int @event, object? data)
    {
        switch (@event)
        {
            case (int)ControllerMessage.CommComplete:
            {
                CommCompleteMessage comm = (CommCompleteMessage)data;
                if (comm.Sender == Scanner && comm.Receiver == Target)
                {
                    if (State == 7)
                    {
                        ShipAi.GetScanResponse(Owner.Id, Target, Good);
                        State = 8;
                    }
                    else if (State == 5)
                    {
                        State = 4;
                    }
                }
                break;
            }

            case (int)ControllerMessage.Heartbeat:
            {
                bool stop = true;
                for (;;)
                {
                    switch (State)
                    {
                        case 1:
                            if (!Enabled)
                            {
                                break;
                            }

                            if (CheckedShips.Count == 0)
                            {
                                List<NpcDirectives?> group = NpcGroups.CollectFollowers(Owner.Leader);
                                foreach (NpcDirectives? member in group)
                                {
                                    CheckedShips.AddUnique(member.Id);
                                }
                            }

                            if (FindTarget())
                            {
                                State = 2;
                                stop = false;

                                NpcDirective.CreateWithPriority(NpcDirectiveType.Trail, out NpcTrailDirective trail, 1);
                                trail.SetTarget(Target, (float)ScanRange);
                                Directives.Add(trail);
                                continue;
                            }
                            stop = true;
                            break;

                        case 2:
                        case 4:
                        {
                            Vector position = default;
                            Matrix3 orientation = default;
                            SpaceObjects.GetLocation(Target, ref position, ref orientation);

                            Vector delta = Owner.GetPosition() - position;
                            float distance = (float)global::System.Math.Sqrt(delta.Y * delta.Y + delta.Z * delta.Z + delta.X * delta.X);
                            if (distance < ScanRange)
                            {
                                State = State == 2 ? 3 : 6;
                                stop = false;
                                continue;
                            }
                            stop = true;
                            break;
                        }

                        case 3:
                            if (!Announce)
                            {
                                State = 4;
                                stop = false;
                                continue;
                            }
                            SendScanEvent(17, 0);
                            State = 5;
                            stop = true;
                            break;

                        case 6:
                        {
                            if (CheckTargetLost())
                            {
                                stop = true;
                                break;
                            }

                            SpaceObjects.EquipmentScanInfo info = new();
                            info.Target = Target;
                            info.Type = 1;
                            info.Activate = true;
                            SpaceObjects.ActivateEquipment(Owner.GetId(), info);

                            FactionProperties? properties = FactionProperties.Find(Owner.Reputation.GetAffiliation());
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
                                    SendScanEvent(18, 0);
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
                                int response = 3;
                                if (!Cargo.Temporary)
                                {
                                    GcsScanEvent found = new GcsScanEvent(Owner.GetSystem(), 19, Owner.GetId());
                                    found.Target = Target;
                                    Scanner = Owner.GetId();
                                    ContentModule.Current._gcsManager.Handle(found);
                                    response = (int)ShipAi.GetScanResponse(Owner.GetId(), Target, Good);
                                }

                                stop = false;
                                if (response == 0)
                                {
                                    SpaceObjects.JettisonEquipment(Target, Cargo.GetId(), CargoCount);
                                    State = 10;
                                }
                                else if (response > 0 && response <= 2)
                                {
                                    SendScanEvent(21, 0);
                                    State = 13;
                                }
                                else
                                {
                                    if (Announce)
                                    {
                                        SendScanEvent(18, 0);
                                    }
                                    Cancel();
                                    stop = true;
                                }
                            }
                            else if (Cargo.Temporary)
                            {
                                State = 13;
                            }
                            else
                            {
                                Elapsed = 0.0f;
                                GcsScanEvent found = new GcsScanEvent(Owner.GetSystem(), 19, Owner.GetId());
                                found.Target = Target;
                                Scanner = Owner.GetId();
                                ContentModule.Current._gcsManager.Handle(found);
                                State = 7;
                                stop = true;
                            }
                            info.Delete();
                            break;
                        }

                        case 8:
                            Elapsed += (float)data;
                            if (FloatToInt(Elapsed) >= ScanResponseTime)
                            {
                                State = 13;
                                stop = false;
                                continue;
                            }
                            stop = true;
                            break;

                        case 10:
                            if (CheckTargetLost())
                            {
                                stop = true;
                                break;
                            }
                            SendScanEvent(20, 0);
                            State = 11;
                            stop = true;
                            break;

                        case 11:
                        case 12:
                            if (LootTimer > 0.0f)
                            {
                                LootTimer -= (float)data;
                                if (LootTimer <= 0.0f)
                                {
                                    LootTimer = -1.0f;
                                    if (Loot.Count != 0)
                                    {
                                        if (State == 11)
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

                        case 13:
                            if (CheckTargetLost())
                            {
                                stop = true;
                                break;
                            }
                            SendScanEvent(22, 0);
                            ShipAttitudes.SetShipAttitude(Owner.GetSystem(), Owner.GetId(), Target, true, true, ReputationScale.HostileMaximum);
                            Cancel();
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

            case (int)ControllerMessage.Jettison:
            {
                if (State == 1 || State == 0 || CheckTargetLost())
                {
                    break;
                }

                JettisonMessage jettison = (JettisonMessage)data;
                if (Target != 0 && jettison.Ship == Target && ContentPlayer.FindByShip(Target) != null && Good == jettison.Good &&
                    jettison.Count == (uint)CargoCount)
                {
                    State = 10;
                    HandleEvent((int)ControllerMessage.Heartbeat, null);
                }
                break;
            }

            case ContentMessage.CombatState:
            {
                CombatStateMessage combat = (CombatStateMessage)data;
                if (combat.Sender == Owner.Id && (int)combat.Type == 0 && State >= 2 && State <= 7)
                {
                    Cancel();
                }
                break;
            }

            case (int)ControllerMessage.SystemExit:
                if (State != 1 && State != 0)
                {
                    SystemExitMessage exit = (SystemExitMessage)data;
                    ContentPlayer? player = ContentPlayer.Find(exit.Client);
                    if (player != null && player.Ship != null && player.GetShipId() == Target)
                    {
                        Cancel();
                    }
                }
                break;

            case (int)ControllerMessage.ObjectDestroyed:
            {
                if (State == 1 || State == 0)
                {
                    break;
                }

                ObjectDestroyedMessage destroyed = (ObjectDestroyedMessage)data;
                if (destroyed.Object == Target)
                {
                    Cancel();
                }
                else if (Loot.Contains(destroyed.Object))
                {
                    Loot.Remove(destroyed.Object);
                    if (Loot.Count == 0)
                    {
                        Cancel();
                    }
                    else if ((State == 11 || State == 12) && LootTimer < 0.0f)
                    {
                        LootTimer = ScanLootDelay;
                    }

                    if (destroyed.Killer != 0 && !ShipAttitudes.IsInGroup(Owner, destroyed.Killer))
                    {
                        int type = (int)destroyed.Type;
                        if (type >= 0 && type <= 2)
                        {
                            SendScanEvent(24, destroyed.Killer);
                        }
                        ShipAttitudes.SetShipAttitude(Owner.GetSystem(), Owner.GetId(), destroyed.Killer, true, true, ReputationScale.HostileMaximum);
                    }
                }
                break;
            }

            case (int)ControllerMessage.Tractored:
            {
                TractoredMessage tractored = (TractoredMessage)data;
                if ((State != 11 && State != 12) || !Loot.Contains(tractored.Loot))
                {
                    break;
                }

                if (tractored.Ship == Owner.Id)
                {
                    if (State == 11 &&
                        (float)Owner.GetCargoOccupied() / Owner.GetCargoHoldSize() > ScanCargoFull)
                    {
                        State = 12;
                    }
                    break;
                }

                if (!ShipAttitudes.IsInGroup(Owner, tractored.Ship))
                {
                    SendScanEvent(24, tractored.Ship);
                    ShipAttitudes.SetShipAttitude(Owner.GetSystem(), Owner.GetId(), tractored.Ship, true, true, ReputationScale.HostileMaximum);
                }
                break;
            }

            case (int)ControllerMessage.LootCreated:
            {
                LootCreatedMessage created = (LootCreatedMessage)data;
                if ((State == 11 || State == 12) && created.Owner == Target && created.Good == Good)
                {
                    Loot.AddUnique(created.Id);
                    if (State == 11)
                    {
                        float occupied = (float)Owner.GetCargoOccupied();
                        if (occupied / Owner.GetCargoHoldSize() > ScanCargoFull)
                        {
                            State = 12;
                            if (LootTimer < 0.0f)
                            {
                                LootTimer = ScanLootDelay;
                            }
                        }
                        else if (Loot.Count == 1 && LootTimer < 0.0f)
                        {
                            LootTimer = ScanLootDelay;
                        }
                    }
                }
                break;
            }
        }

        return GetStatus();
    }

    public override int Update(DirectiveList directives)
    {
        directives.CopyFrom(this.Directives);
        this.Directives.Clear();
        return GetStatus();
    }

    internal const float ScanLootDelay = 3.1f;
    internal const float ScanResponseTime = 20.0f;
    internal const float ScanCargoFull = 0.7f;
    internal const float AttackRange = -1.0f;
}
