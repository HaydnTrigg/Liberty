
namespace Liberty.Game.Common;
using static Liberty.Game.Common.LaneAction_cpp;

public partial class LaneAction
{
    public LaneAction(IObjInspect? entrance_ring, IObjInspect? second_ring, IObjRW? obj, bool instant, float position)
    {
        ship.set(obj);
        entrance = entrance_ring;
        second = second_ring;

        forward = true;
        uint id = 0;
        entrance_ring!.traverse_rings(ref id, true);
        if (id != second_ring!.get_id())
        {
            forward = false;
        }

        unknown95 = false;
        unknownF8 = false;
        get_ring(entrance_ring, current);
        get_ring(second_ring, next);
        this.instant = instant;
        this.position = position;
        state = FINISHED;
        disrupted = false;
        time = 0.0f;
        speed = 0.0f;
        minSpeed = 0.0f;
        exitSpeed = 0.0f;
        start();
    }

    protected bool start()
    {
        if (instant)
        {
            state = CRUISING;
            uint id = 0;
            next.ring!.traverse_rings(ref id, forward);
            if (id == 0)
            {
                state = ARRIVING;
            }
            minSpeed = 80.0f / LANE_SPEED;
            speed = 1.0f;
            time = 3.0f;
        }
        else
        {
            state = ACCELERATING;
            float squared = ship.get()!.get_velocity().MagnitudeSquared();
            speed = minSpeed = squared * fast_inv_sqrt(squared) / LANE_SPEED;
        }

        CObject? obj = ship.get()!.cobject();
        obj!.enable_collisions_r(false);
        eqobj_of(ship.get())!.set_control_exclusion(3);
        PhySys.Controller.Register(this, obj);
        startOrient = new Quaternion(ship.get()!.get_orientation());
        lanePos = ship.get()!.get_position();
        return true;
    }

    protected bool advance(LaneAction.Ring from, LaneAction.Ring to, ref float progress, ref Transform @out)
    {
        Vector start = from.hardpoint.Translation;
        Vector end = to.hardpoint.Translation;
        Vector ship_pos = ship.get()!.get_position();
        float length = (end - start).Magnitude();
        if (length > 0.00001)
        {
            Vector dir = end - start;
            dir.Normalize();
            float along = Vector.Dot(ship_pos - start, dir) / Vector.Dot(dir, dir);
            progress = along / length;
            @out.Translation = dir * along + start;
        }
        else
        {
            progress = 0.0f;
            @out.Translation = start;
        }
        @out.Orientation = from.hardpoint.Orientation;
        return true;
    }

    protected void get_ring(IObjInspect? ring, LaneAction.Ring info)
    {
        info.ring = ring;
        Vector hp_pos = default;
        Matrix3 orientation = new Matrix3();
        ring!.get_hardpoint("HpRightLane", ref hp_pos, ref orientation);
        info.hardpoint.Translation = hp_pos;
        if (forward)
        {
            info.hardpoint.Orientation = orientation;
        }
        else
        {
            Matrix3 left = new Matrix3();
            ring.get_hardpoint("HpLeftLane", ref hp_pos, ref left);
            info.hardpoint.Translation = hp_pos;
            Matrix3 turn = new Matrix3();
            turn.SetYRotation(MathConstants.Pi);
            info.hardpoint.Orientation = turn * orientation;
        }
    }

    public virtual void simulate(float delta)
    {
        if (ship.get() == null || state == LEFT)
        {
            finish(false);
            return;
        }

        Transform ship_xform = ship.get()!.get_transform();
        float dt = delta;
        time += dt;
        float progress = 0.0f;
        LaneAction.Ring to = next;

        if (state == LEAVING)
        {
            xform = ship.get()!.get_transform();
            if (exitSpeed == 0.0f)
            {
                exitSpeed = speed;
            }
            if (disrupted)
            {
                Matrix3 turn = new Matrix3();
                turn = Matrix3.Identity;
                turn.YRotateRight((float)(dt * -0.56));
                xform.Orientation = turn * xform.Orientation;
            }
            float rate = (float)(exitSpeed - minSpeed * 0.4);
            speed -= rate * dt;
            if (speed <= minSpeed)
            {
                speed = minSpeed;
                state = LEFT;
                finish(false);
                return;
            }
        }
        else
        {
            advance(current, to, ref progress, ref xform);
        }

        IObjInspect? ring = to.ring;
        if (ring != null)
        {
            float hit_pts = 1.0f;
            ring.get_status(ref hit_pts);
            if (hit_pts != 1.0f && progress >= 0.5)
            {
                if (ship.get()!.is_player())
                {
                    ship.get()!.request_dock_cancel(1, 0);
                }
                disrupted = true;
                state = LEAVING;
                return;
            }
        }

        if (state == ACCELERATING || state == CRUISING || state == ARRIVING)
        {
            if (progress >= 1.0f)
            {
                IObjDB? db = CSimple.cast(ship.get()!.cobject())!.objectDB;
                if (db != null)
                {
                    uint id = 0;
                    to.ring!.traverse_rings(ref id, forward);
                    current.CopyFrom(to);
                    if (id != 0)
                    {
                        IObjInspect? found = db.find_object(id);
                        get_ring(found, to);
                        progress = (float)(progress % 1.0);
                        if (state != ARRIVING)
                        {
                            uint after = id;
                            to.ring!.traverse_rings(ref after, forward);
                            if (after == 0)
                            {
                                state = ARRIVING;
                            }
                        }
                    }
                    else
                    {
                        to.ring = null;
                        state = LEAVING;
                    }
                }
            }

            IObjRW? leader = null;
            ship.get()!.get_formation_leader(ref leader);
            if (leader != null && leader != ship.get())
            {
                Vector offset = default;
                ship.get()!.get_formation_offset(ref offset);
                offset.Z = 0.0f;
                xform.Translation += xform.Rotate(offset);
            }
            else if (!ship.get()!.is_player())
            {
                IObjRW? followed = null;
                ship.get()!.get_follow_leader(ref followed);
                if (followed != null)
                {
                    Vector offset = default;
                    ship.get()!.get_follow_offset(ref offset);
                    offset.Z = 0.0f;
                    xform.Translation += xform.Rotate(offset);
                }
            }

            if (!SinglePlayer() && leader != null && leader != ship.get())
            {
                bool in_lane = true;
                leader.is_using_tradelane(ref in_lane);
                if (!in_lane)
                {
                    Vector normal = -ship_xform.Orientation.GetK();
                    normal.Normalize();
                    float distance = Vector.Dot(normal, ship_xform.Translation) - Vector.Dot(normal, leader.get_position());
                    if (distance > -500.0)
                    {
                        state = LEAVING;
                        return;
                    }
                }
            }
        }

        switch (state)
        {
            case ACCELERATING:
                speed += (float)(dt * 0.125);
                if (speed >= 1.0f)
                {
                    state = CRUISING;
                    speed = 1.0f;
                }
                break;

            case CRUISING:
                speed = 1.0f;
                break;

            case ARRIVING:
            {
                float end_speed = (float)(400.0 / LANE_SPEED);
                speed = 1.0f - (1.0f - end_speed) * progress;
                break;
            }
        }

        float lane_speed = LANE_SPEED * speed;
        Vector step = -xform.Orientation.GetK() * (lane_speed * dt);
        xform.Translation += step;
        lanePos += step;

        if (state == ACCELERATING && time < 3.0)
        {
            float t = (float)(time * (1.0 / 3.0));
            xform.Orientation = new Matrix3(Quaternion.Slerp(startOrient, new Quaternion(xform.Orientation), t));
            xform.Translation = lanePos * (1.0f - t) + xform.Translation * t;
        }

        CObject? obj = ship.get()!.cobject();
        if (obj != null && (obj.objectClass & CObject.Class.CSHIP_OBJECT) == CObject.Class.CSHIP_OBJECT)
        {
            ((CShip)obj).set_tradelane_speed(lane_speed);
        }
        obj!.beam_object(xform.Translation, xform.Orientation, true);
    }

    public void request_exit()
    {
        disrupted = true;
        state = LEAVING;
    }

    public uint get_entrance_ring()
    {
        return entrance != null ? entrance.get_id() : 0;
    }

    public uint get_exit_ring()
    {
        return current.ring != null ? current.ring.get_id() : 0;
    }

    public override string? get_id()
    {
        return "LaneAction";
    }

    public void finish(bool stopped)
    {
        if (state == FINISHED)
        {
            return;
        }

        state = FINISHED;
        PhySys.Controller.UnRegister(this);
        if (ship.get() != null)
        {
            CEqObj? eqobj = eqobj_of(ship.get());
            eqobj!.set_control_exclusion(0);
            eqobj.enable_collisions_r(true);
            if (!stopped)
            {
                ship.get()!.stop_tradelane();
            }
            ship.get()!.set_throttle(1.0f);
        }
    }
}

public static partial class Globals
{
    public static int get_lane_start(IObjInspect? self, IObjInspect? ring, ref IObjInspect? start, ref Vector pos, ref Vector dir, IObjDB? db)
    {
        if (self == null || ring == null)
        {
            return -4;
        }

        bool forward = false;
        int result = start != null ? start.get_lane_direction(ring.get_transform(), ref forward)
            : ring.get_lane_direction(self.get_transform(), ref forward);
        if (result != 0)
        {
            return -4;
        }

        uint id = 0;
        ring.traverse_rings(ref id, forward);
        start = db!.find_object(id);
        if (start == null)
        {
            forward = !forward;
            ring.traverse_rings(ref id, forward);
            start = db.find_object(id);
            if (start == null)
            {
                return -4;
            }
        }

        Vector hp_pos = default;
        Matrix3 hp_orient = new Matrix3();
        if (ring.get_hardpoint(forward ? "HpRightLane" : "HpLeftLane", ref hp_pos, ref hp_orient) != 0)
        {
            return -5;
        }
        pos = hp_pos;
        dir = normalized(start.get_position() - ring.get_position());
        return 0;
    }
}

internal static partial class LaneAction_cpp
{
    internal const float LANE_SPEED = 2500.0f;

    internal static CEqObj? eqobj_of(IObjRW? ship)
    {
        CObject? @object = ship!.cobject();
        return @object != null && (@object.objectClass & CObject.Class.CEQOBJ_MASK) == CObject.Class.CEQOBJ_MASK ? (CEqObj)@object : null;
    }
}
