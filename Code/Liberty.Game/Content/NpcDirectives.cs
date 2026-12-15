using System;
using System.Collections.Generic;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.Docking;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Space;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content;

public class NpcDirectives : ControlledObject, ShipAi.IDirectiveCallback
{
    public virtual bool IsNpcShip()
    {
        return false;
    }

    public virtual bool IsInCombat()
    {
        return InCombat;
    }

    public void ResetDirectives()
    {
        Directives.Clear();
        CurrentIndex = -1;
    }

    public DirectiveList GetDirectives()
    {
        return Directives.Clone();
    }

    public uint GetController()
    {
        return Controller;
    }

    public int GetFormationPosition()
    {
        return (int)FormationPosition;
    }

    public int GetLeaderId()
    {
        return Leader;
    }

    public bool InCombat;

    public bool BeingScanned;

    public ObjectId LaneEntryRing;

    public ObjectId LaneEndRing;

    public List<uint> Members = new();

    public ArchetypeId ShipArchetype;

    public List<(ObjectId Ship, float Value)> Threats = new();

    public uint FormationPosition;

    public Formation? Formation;

    public Formation RequiredFormation => Formation ?? throw new InvalidOperationException("The ship is in no formation.");

    public int Leader;

    public DirectiveList Directives = new();

    public int CurrentIndex = -1;

    public ShipAi.DirectivePriority Priority;

    public NpcDirective? Current;

    public uint Controller;

    protected override void Destruct()
    {
        Directives.Clear();
        base.Destruct();
    }

    public static bool IsFollower(NpcDirectives npc)
    {
        return npc.FormationPosition != 0 && npc.Leader != -1;
    }

    public NpcDirectives(NpcDirectivesInfo info) : base(info)
    {
        InCombat = false;
        BeingScanned = false;
        LaneEntryRing = ObjectId.None;
        LaneEndRing = ObjectId.None;
        Members = new List<uint>(info.GetMembers());
        ShipArchetype = info.GetShipArchetype();
        FormationPosition = info.GetFormationPosition();
        Formation = info.GetFormation();
        Leader = info.GetLeaderId();
        Priority = info.GetPriority();
        Controller = info.GetController();
    }

    public uint GetCargoHoldSize()
    {
        uint size = 0;
        GameApi.GetCargoHoldSize(ShipArchetype, ref size);
        return size;
    }

    public uint GetCargoOccupied()
    {
        uint occupied = 0;
        SpaceObjects.GetCargoSpaceOccupied(Id, ref occupied);
        return occupied;
    }

    public void AddThreat(ObjectId ship, float value)
    {
        if (!ship.IsValid)
        {
            return;
        }

        for (int index = 0; index < Threats.Count; index++)
        {
            if (Threats[index].Ship == ship)
            {
                Threats[index] = (ship, Threats[index].Value + value);
                return;
            }
        }
        Threats.Add((ship, value));
    }

    public void GetTopThreats(ref ObjectId player, ref ObjectId any)
    {
        (ObjectId Ship, float Value) bestAny = (ObjectId.None, 0.0f);
        (ObjectId Ship, float Value) bestPlayer = (ObjectId.None, 0.0f);

        foreach ((ObjectId Ship, float Value) threat in Threats)
        {
            if (ContentPlayer.FindByShip(threat.Ship) != null && threat.Value >= bestPlayer.Value)
            {
                bestPlayer = threat;
            }
            if (threat.Value >= bestAny.Value)
            {
                bestAny = threat;
            }
        }

        player = bestPlayer.Ship;
        any = bestAny.Ship;
    }

    public bool IsMember(uint id)
    {
        return Members.Contains(id);
    }

    public bool IsClassMember(uint archetype)
    {
        VectorSet<uint>? shipClass = ShipClasses.Find(archetype);
        if (shipClass == null)
        {
            return false;
        }

        foreach (uint member in shipClass)
        {
            if (IsMember(member))
            {
                return true;
            }
        }
        return false;
    }

    public NpcDirectives GetLeader()
    {
        if (FormationPosition != 0 && Leader != -1)
        {
            return NpcGroups.CollectFollowers(Leader)[0];
        }
        return this;
    }

    public void SetLeader(int leader, uint formationPosition, Formation? formation)
    {
        this.Leader = leader;
        FormationPosition = formationPosition;
        Formation = formation;
    }

    public void SetLaneRings(ObjectId entryRing, ObjectId endRing)
    {
        LaneEntryRing = entryRing;
        LaneEndRing = endRing;
    }

    public bool InTradeLane()
    {
        return LaneEntryRing != ObjectId.None;
    }

    public void GetLaneRings(ref ObjectId entryRing, ref ObjectId endRing)
    {
        entryRing = LaneEntryRing;
        endRing = LaneEndRing;
    }

    public void CancelDirectives()
    {
        ShipAi.CancelDirective operation = new();
        ShipAi.SubmitDirective(Id, operation);
        ResetDirectives();
    }

    public void AddDirective(NpcDirective directive)
    {
        Directives.Add(directive);
    }

    public virtual void DirectiveEvent()
    {
        if (Directives.Count != 0)
        {
            NextDirective();
        }
    }

    public void SetDirectives(DirectiveList list, ShipAi.DirectivePriority priority)
    {
        this.Priority = priority;
        CancelDirectives();
        Directives.CopyFrom(list);
        CurrentIndex = -1;
        NextDirective();
    }

    public void CopyDirectives(NpcDirectives other)
    {
        CancelDirectives();
        Directives.CopyFrom(other.Directives);

        if (Directives.Count != 0 && Directives[0].GetDirectiveType() == NpcDirectiveType.Dock && Directives[0] is NpcDockDirective dock)
        {
            uint index = 0;
            if (DockRequests.FindDockReservation(Id, ref dock.Operation.Target, ref index))
            {
                dock.Operation.UseIndex = true;
                dock.Operation.Index = (int)index;
            }
        }

        CurrentIndex = -1;
        NextDirective();
    }

    public void NextDirective()
    {
        NpcDirective? directive = null;

        if (CurrentIndex != -1)
        {
            Directives.RemoveAt(CurrentIndex);
            if (CurrentIndex == Directives.Count)
            {
                CurrentIndex = -1;
            }
            else
            {
                directive = Directives[CurrentIndex];
            }
        }
        else if (Directives.Count != 0)
        {
            CurrentIndex = 0;
            directive = Directives[0];
        }

        if (directive != null)
        {
            Current = directive;
            if (!directive.Execute(this))
            {
                NextDirective();
            }
        }
    }

    public void RestartDirectives()
    {
        CurrentIndex = -1;
        NextDirective();
    }

    public bool DirectivesDone()
    {
        return Directives.Count == 0;
    }

    public virtual NpcDirective? GetCurrent()
    {
        return Current;
    }

    public NpcDirective RequiredCurrent => GetCurrent() ?? throw new InvalidOperationException("The ship has started no directive.");

    public bool SubmitDirective(ShipAi.Operation operation)
    {
        return ShipAi.SubmitDirective(Id, operation) == ShipAi.OperationResult.Accepted;
    }

    public ShipAi.DirectivePriority GetPriority()
    {
        return Priority;
    }

    public void SetPriority(ShipAi.DirectivePriority priority)
    {
        this.Priority = priority;
        ShipAi.SetDirectivePriority(Id, priority);
    }

    public bool IsSpacePop()
    {
        return Controller == ContentModule.Current._spacePopController;
    }
}
