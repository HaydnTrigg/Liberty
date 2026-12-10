
namespace Liberty.Game.Content;
using static Liberty.Game.Content.NpcDirectives_cpp;

public partial class NpcDirectives
{
    public NpcDirectives(NpcDirectivesInfo? info) : base(info)
    {
        in_combat = false;
        being_scanned = false;
        lane_entry_ring = 0;
        lane_end_ring = 0;
        members = info!.get_members().Clone();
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

        for (StdVector<StdPair<uint, float>>.Iterator it = threats.begin(); it != threats.end(); ++it)
        {
            if (it.Value.first == ship)
            {
                it.Value.second += value;
                return;
            }
        }
        threats.push_back(new StdPair<uint, float>(ship, value));
    }

    public void get_top_threats(ref uint player, ref uint any)
    {
        StdPair<uint, float> best_any = new(0, 0.0f);
        StdPair<uint, float> best_player = new(0, 0.0f);

        for (StdVector<StdPair<uint, float>>.Iterator it = threats.begin(); it != threats.end(); ++it)
        {
            if (FindPlayerByShip(it.Value.first) != null && it.Value.second >= best_player.second)
            {
                best_player = it.Value;
            }
            if (it.Value.second >= best_any.second)
            {
                best_any = it.Value;
            }
        }

        player = best_player.first;
        any = best_any.first;
    }

    public bool is_member(uint id)
    {
        return find_member(id) != members.end();
    }

    public bool is_class_member(uint arch)
    {
        VectorSet<uint>? ship_class = FindShipClass(arch);
        if (ship_class == null)
        {
            return false;
        }

        for (StdVector<uint>.Iterator it = ship_class.begin(); it != ship_class.end(); ++it)
        {
            if (is_member(it.Value))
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
            StdVector<NpcDirectives?> group = new();
            CollectFollowers(group, leader);
            return group.front();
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
        directives.add(directive);
    }

    public virtual void directive_event(uint arg0, uint arg1)
    {
        if (!directives.empty())
        {
            next_directive();
        }
    }

    public void set_directives(DirectiveList list, Pub.AI.DirectivePriority priority)
    {
        this.priority = priority;
        cancel_directives();
        directives.CopyFrom(list);
        current_it = directives.end();
        next_directive();
    }

    public void copy_directives(NpcDirectives other)
    {
        cancel_directives();
        directives.CopyFrom(other.directives);

        if (!directives.empty() && directives.front()!.get_type() == NPC_DIRECTIVE_DOCK)
        {
            NpcDockDirective dock = (NpcDockDirective)directives.front()!;
            uint index = 0;
            if (FindDockReservation(id, ref dock.op.target, ref index, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<uint>()))
            {
                dock.op.useIndex = true;
                dock.op.index = (int)index;
            }
        }

        current_it = directives.end();
        next_directive();
    }

    public void next_directive()
    {
        using ComPtr<NpcDirective> directive = new();

        if (current_it != directives.end())
        {
            current_it = directives.release(current_it);
            if (current_it != directives.end())
            {
                directive.Assign(current_it.Value);
            }
        }
        else if (!directives.empty())
        {
            current_it = directives.begin();
            directive.Assign(current_it.Value);
        }

        if (directive.ptr != null)
        {
            current.CopyFrom(directive);
            if (!directive.ptr.execute(this))
            {
                next_directive();
            }
        }
    }

    public void restart_directives()
    {
        current_it = directives.end();
        next_directive();
    }

    public bool directives_done()
    {
        return directives.empty();
    }

    public virtual global::Liberty.Game.Runtime.ComPtr<NpcDirective>? get_current()
    {
        return current;
    }

    public virtual void release_current()
    {
        current.free();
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

internal static partial class NpcDirectives_cpp
{
}
