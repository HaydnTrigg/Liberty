
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Patrols_cpp;

public partial class PatrolBehavior
{
    public PatrolBehavior(MetaBehaviorParams? @params) : base(@params)
    {
        active = true;
        scan_enabled = true;
        state = 0;

        path = new PathTask(@params);
        scan = new ScanTask(@params.owner);
        AddGuidedShip(owner);
    }

    protected PatrolBehavior(PatrolBehavior other) : base(other)
    {
        active = other.active;
        scan_enabled = other.scan_enabled;
        state = other.state;

        path = other.path != null ? (PathTask)other.path.clone() : null;
        scan = other.scan != null ? (ScanTask)other.scan.clone() : null;
    }

    protected override void Destruct()
    {
        if (owner != null)
        {
            RemoveGuidedShip(owner);
        }
        path?.Delete();
        scan?.Delete();
        base.Destruct();
    }

    public override MetaBehavior? clone()
    {
        return Clone();
    }

    public override void reset()
    {
        state = 0;
    }

    public override void set_owner(NpcShip? owner)
    {
        if (this.owner != null)
        {
            RemoveGuidedShip(this.owner);
        }
        this.owner = owner;
        path.set_owner(owner);
        scan.set_owner(owner);
        if (this.owner != null)
        {
            AddGuidedShip(this.owner);
        }
    }

    public override void scan_state_change(bool enable)
    {
        scan_enabled = enable;
        scan.set_enabled(enable && active);
    }

    public override void handle_event(int @event, object? data)
    {
        int status = scan.get_status();
        int result = scan.handle_event(@event, data);

        if (result == 1)
        {
            state = 5;
            apply();
        }
        else if (status != result)
        {
            state = 1;
            apply();
        }
    }

    public override void apply()
    {
        bool done = false;

        while (!done)
        {
            switch (state)
            {
                case 0:
                    state = 1;
                    break;

                case 1:
                {
                    DirectiveList directives = new();
                    if (path.update(directives) == 3)
                    {
                        state = 2;
                    }
                    else
                    {
                        owner.set_directives(directives, (Pub.AI.DirectivePriority)0);
                        done = true;
                    }
                    directives.Delete();
                    break;
                }

                case 5:
                {
                    DirectiveList directives = new();
                    if (scan.update(directives) == 1)
                    {
                        if (!directives.empty())
                        {
                            owner.set_directives(directives, (Pub.AI.DirectivePriority)0);
                        }
                        done = true;
                    }
                    else
                    {
                        state = 1;
                    }
                    directives.Delete();
                    break;
                }

                case 2:
                    active = false;
                    scan.set_enabled(scan_active());
                    dock();
                    state = 3;
                    done = true;
                    break;

                case 3:
                {
                    uint target = 0;
                    uint index = 0;
                    if (!FindDockReservation(owner.get_id(), ref target, ref index, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<uint>()))
                    {
                        reverse_route();
                        state = 1;
                    }
                    else
                    {
                        wait();
                        state = 4;
                        done = true;
                    }
                    break;
                }

                case 4:
                {
                    launch();
                    reverse_route();

                    StdVector<int> points = new();
                    path.path.get_object_points(destination, points);
                    int count = points.size();
                    path.turn(count != 0 ? points[count * CRuntime.rand() / 0x8000] : path.end);

                    state = 1;
                    active = true;
                    scan.set_enabled(scan_active());
                    done = true;
                    break;
                }
            }
        }
    }

    public override bool get_destination(ref int kind, ref Vector position, ref uint @object, ref float radius)
    {
        if (!path.get_destination(ref kind, ref position, ref @object, ref radius))
        {
            kind = 2;
            @object = destination;
        }
        return true;
    }

    public override int get_waypoints_left()
    {
        return path.get_points_left();
    }
}

public partial class PathTask
{
    public override BehaviorTask? clone()
    {
        return Clone();
    }

    public override int get_status()
    {
        switch (state)
        {
            case 1:
            case 2:
                return 1;

            case 4:
                return 3;
        }
        return 2;
    }

    public bool get_destination(ref int kind, ref Vector position, ref uint @object, ref float radius)
    {
        radius = PATH_POINT_RADIUS;
        if (state != 1 && state != 2 && state != 3)
        {
            return false;
        }

        state = 3;
        kind = 3;

        Vector delta = path.points[index] - owner.get_position();
        if (delta.MagnitudeSquared() > MAX_TRADE_DISTANCE_SQUARED)
        {
            delta.Normalize();
            position = delta * MAX_TRADE_DISTANCE + owner.get_position();
        }
        else
        {
            position = path.points[index];
        }
        return true;
    }

    public int get_points_left()
    {
        if (state != 2 && state != 1)
        {
            return 0;
        }

        int count = path.points.size();
        if (direction > 0)
        {
            return index <= end ? end - index : end - index + count + 1;
        }
        return index >= end ? index - end : index - end + count + 1;
    }

    public void next_point()
    {
        if (index == end)
        {
            return;
        }

        int last = path.points.size() - 1;
        if (direction == -1 && index == 0)
        {
            if (path.loop)
            {
                index = last - 1;
            }
            else
            {
                direction = 1;
                index = 1;
            }
        }
        else if (direction == 1 && index == last)
        {
            if (path.loop)
            {
                index = 1;
            }
            else
            {
                index--;
                direction = -1;
            }
        }
        else
        {
            index += direction;
        }
    }

    public override int update(DirectiveList directives)
    {
        switch (state)
        {
            case 1:
            {
                using ComPtr<NpcGotoDirective> go = new();
                NewDirective(NPC_DIRECTIVE_GOTO_VEC, go, 1);
                go.ptr.set_target(path.points[index], PATH_POINT_RADIUS, -1.0f, 0, false, false);
                go.ptr.op.keepMoving = true;
                directives.add(go.ptr);
                state = 2;
                break;
            }

            case 2:
            {
                NpcDirective? current = owner.get_current().ptr;
                if (current.get_type() == NPC_DIRECTIVE_GOTO_VEC)
                {
                    Vector target = ((NpcGotoDirective)current).op.position;
                    if (index != end)
                    {
                        if (target.Equal(path.points[index], 1.0f))
                        {
                            next_point();
                        }
                    }
                    else if (target.Equal(path.points[index], 1.0f))
                    {
                        state = 4;
                    }
                }

                if (state != 4)
                {
                    using ComPtr<NpcGotoDirective> go = new();
                    NewDirective(NPC_DIRECTIVE_GOTO_VEC, go, 1);
                    go.ptr.set_target(path.points[index], PATH_POINT_RADIUS, -1.0f, 0, false, false);
                    go.ptr.op.keepMoving = true;
                    directives.add(go.ptr);
                }
                break;
            }

            case 3:
                state = 2;
                update(directives);
                break;
        }

        return get_status();
    }
}

internal static partial class Patrols_cpp
{
    internal const float PATH_POINT_RADIUS = 500.0f;
}
