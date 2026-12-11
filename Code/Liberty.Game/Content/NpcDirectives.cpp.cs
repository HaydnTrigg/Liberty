
namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class NpcDirectives
{
    public NpcDirectives(NpcDirectivesInfo? info) : base(info)
    {
        in_combat = false;
        being_scanned = false;
        lane_entry_ring = 0;
        lane_end_ring = 0;
        members = new List<uint>(info!.get_members());
        ship_arch = info.get_ship_arch();
        formation_position = info.get_formation_position();
        formation = info.get_formation();
        leader = info.get_leader_id();
        priority = info.get_priority();
        controller = info.get_controller();
    }

    public uint get_cargo_hold_size()
    {
        uint size = 0;
        Pub.GetCargoHoldSize(ship_arch, ref size);
        return size;
    }

    public uint get_cargo_occupied()
    {
        uint occupied = 0;
        Pub.SpaceObj.GetCargoSpaceOccupied(id, ref occupied);
        return occupied;
    }

    public void add_threat(uint ship, float value)
    {
        if (IsNullID(ship))
        {
            return;
        }

        for (int index = 0; index < threats.Count; index++)
        {
            if (threats[index].Ship == ship)
            {
                threats[index] = (ship, threats[index].Value + value);
                return;
            }
        }
        threats.Add((ship, value));
    }

    public void get_top_threats(ref uint player, ref uint any)
    {
        (uint Ship, float Value) best_any = (0, 0.0f);
        (uint Ship, float Value) best_player = (0, 0.0f);

        foreach ((uint Ship, float Value) threat in threats)
        {
            if (FindPlayerByShip(threat.Ship) != null && threat.Value >= best_player.Value)
            {
                best_player = threat;
            }
            if (threat.Value >= best_any.Value)
            {
                best_any = threat;
            }
        }

        player = best_player.Ship;
        any = best_any.Ship;
    }

    public bool is_member(uint id)
    {
        return members.Contains(id);
    }

    public bool is_class_member(uint arch)
    {
        VectorSet<uint>? ship_class = FindShipClass(arch);
        if (ship_class == null)
        {
            return false;
        }

        foreach (uint member in ship_class)
        {
            if (is_member(member))
            {
                return true;
            }
        }
        return false;
    }

    public NpcDirectives? get_leader()
    {
        if (formation_position != 0 && leader != -1)
        {
            return CollectFollowers(leader)[0];
        }
        return this;
    }

    public void set_leader(int leader, uint a, Formation? b)
    {
        this.leader = leader;
        formation_position = a;
        formation = b;
    }

    public void set_lane_rings(uint a, uint b)
    {
        lane_entry_ring = a;
        lane_end_ring = b;
    }

    public bool in_trade_lane()
    {
        return lane_entry_ring != 0;
    }

    public void get_lane_rings(ref uint a, ref uint b)
    {
        a = lane_entry_ring;
        b = lane_end_ring;
    }

    public void cancel_directives()
    {
        Pub.AI.DirectiveCancelOp op = new();
        Pub.AI.SubmitDirective(id, op);
        reset_directives();
    }

    public void add_directive(NpcDirective? directive)
    {
        directives.Add(directive);
    }

    public virtual void directive_event()
    {
        if (directives.Count != 0)
        {
            next_directive();
        }
    }

    public void set_directives(DirectiveList list, Pub.AI.DirectivePriority priority)
    {
        this.priority = priority;
        cancel_directives();
        directives.CopyFrom(list);
        current_index = -1;
        next_directive();
    }

    public void copy_directives(NpcDirectives other)
    {
        cancel_directives();
        directives.CopyFrom(other.directives);

        if (directives.Count != 0 && directives[0]!.get_type() == NPC_DIRECTIVE_DOCK)
        {
            NpcDockDirective dock = (NpcDockDirective)directives[0]!;
            uint index = 0;
            if (FindDockReservation(id, ref dock.op.target, ref index))
            {
                dock.op.useIndex = true;
                dock.op.index = (int)index;
            }
        }

        current_index = -1;
        next_directive();
    }

    public void next_directive()
    {
        NpcDirective? directive = null;

        if (current_index != -1)
        {
            directives.RemoveAt(current_index);
            if (current_index == directives.Count)
            {
                current_index = -1;
            }
            else
            {
                directive = directives[current_index];
            }
        }
        else if (directives.Count != 0)
        {
            current_index = 0;
            directive = directives[0];
        }

        if (directive != null)
        {
            current = directive;
            if (!directive.execute(this))
            {
                next_directive();
            }
        }
    }

    public void restart_directives()
    {
        current_index = -1;
        next_directive();
    }

    public bool directives_done()
    {
        return directives.Count == 0;
    }

    public virtual NpcDirective? get_current()
    {
        return current;
    }

    public bool submit_directive(Pub.AI.BaseOp? op)
    {
        return (int)Pub.AI.SubmitDirective(id, op) == 1;
    }

    public Pub.AI.DirectivePriority get_priority()
    {
        return priority;
    }

    public void set_priority(Pub.AI.DirectivePriority priority)
    {
        this.priority = priority;
        Pub.AI.set_directive_priority(id, priority);
    }
}
