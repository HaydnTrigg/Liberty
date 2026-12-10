
namespace Liberty.Game.Common;

public partial class PathfindRay
{
    public partial class Hit
    {
        public Hit()
        {
            life = 0.0f;
        }

        public float life;
        public Vector position;
        public Vector normal;
    }

    public partial class Memory
    {
        public Memory()
        {
            next = 0;
        }

        public PathfindRay.Hit[] hits = Arrays.New<PathfindRay.Hit>(25);
        public int next;
    }

    public partial class Blocker
    {
        public Blocker()
        {
            reset();
        }

        public void reset()
        {
            avoiding = false;
            blocked = false;
            obstacle = 0;
            speed_ratio = 0.0f;
            hold_time = 0.0f;
        }

        public bool avoiding;
        public Vector hit_position;
        public uint obstacle;
        public Vector direction;
        public Vector point;
        public bool blocked;
        public float hold_time;
        public float speed_ratio;
    }

    public PathfindRay()
    {
    }

    public bool is_blocked()
    {
        return blocker.avoiding || blocker.blocked;
    }

    public IBehaviorManager? manager;
    public uint system;
    public float length;
    public float width;
    public float time;
    public PathfindRay.Memory memory = new();
    public PathfindRay.Blocker blocker = new();
}

public partial class PathfindManager
{
    public partial class Box
    {
        public bool get_closest_point(in Vector p, ref Vector q)
        {
            bool outside = false;

            float dx = global::System.MathF.Abs(p.X) - extent.X;
            if (dx >= 0.0f)
            {
                q.X = (float)global::System.Math.CopySign((double)extent.X, (double)p.X);
                outside = true;
            }
            else
            {
                q.X = p.X;
            }

            float dy = global::System.MathF.Abs(p.Y) - extent.Y;
            if (dy >= 0.0f)
            {
                q.Y = (float)global::System.Math.CopySign((double)extent.Y, (double)p.Y);
                outside = true;
            }
            else
            {
                q.Y = p.Y;
            }

            float dz = global::System.MathF.Abs(p.Z) - extent.Z;
            if (dz >= 0.0f)
            {
                q.Z = (float)global::System.Math.CopySign((double)extent.Z, (double)p.Z);
                outside = true;
            }
            else
            {
                q.Z = p.Z;
            }

            if (!outside)
            {
                if (dx >= dy)
                {
                    if (dx >= dz)
                    {
                        q.X = (float)global::System.Math.CopySign((double)extent.X, (double)p.X);
                    }
                    else
                    {
                        q.Z = (float)global::System.Math.CopySign((double)extent.Z, (double)p.Z);
                    }
                }
                else if (dy >= dz)
                {
                    q.Y = (float)global::System.Math.CopySign((double)extent.Y, (double)p.Y);
                }
                else
                {
                    q.Z = (float)global::System.Math.CopySign((double)extent.Z, (double)p.Z);
                }
            }
            return outside;
        }

        public float get_distance_squared(in Vector p)
        {
            Vector local = Matrix3.TransposeMultiply(xform.Orientation, p - xform.Translation);
            Vector closest = default;
            bool outside = get_closest_point(local, ref closest);
            Vector delta = local - closest;
            float distance = delta.MagnitudeSquared();
            if (!outside)
            {
                distance = -distance;
            }
            return distance;
        }

        public bool contains(in Vector p)
        {
            return get_distance_squared(p) < 0.0f;
        }

        public Transform xform = Transform.Identity;
        public Vector extent;
    }

    public partial class Sphere
    {
        public float get_distance(in Vector p)
        {
            Vector d = p - center;
            return d.Magnitude() - radius;
        }

        public Vector center;
        public float radius;
    }

    public partial class UserZone : IClone<UserZone>
    {
        public int type;
        public int exclude;
        public PathfindManager.Sphere sphere = new();
        public PathfindManager.Box box = new();
        public uint @object;

        public UserZone Clone()
        {
            UserZone copy = new UserZone();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(UserZone other)
        {
            type = other.type;
            exclude = other.exclude;
            sphere.center = other.sphere.center;
            sphere.radius = other.sphere.radius;
            box.xform = other.box.xform;
            box.extent = other.box.extent;
            @object = other.@object;
        }
    }

    public partial class Segment
    {
        public Segment()
        {
        }

        public Vector start;
        public Vector delta;
    }

    public partial class Capsule : IClone<Capsule>
    {
        public Vector get_center()
        {
            return axis.start + axis.delta * 0.5f;
        }

        public float radius;
        public PathfindManager.Segment axis = new();

        public Capsule Clone()
        {
            Capsule copy = new Capsule();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Capsule other)
        {
            radius = other.radius;
            axis.start = other.axis.start;
            axis.delta = other.axis.delta;
        }
    }

    public partial class Avoidance
    {
        public Avoidance()
        {
            reset();
        }

        public void reset()
        {
            state = 3;
            direction = new Vector(0.0f, 0.0f, 0.0f);
            sharp_turn = false;
            in_atmosphere = false;
        }

        public int state;
        public Vector direction;
        public bool sharp_turn;
        public bool in_atmosphere;
    }

    public partial struct Timer
    {
        public Timer()
        {
            time = 0.0f;
            period = 1.0f;
        }

        public void set(float p)
        {
            period = p;
            time = random_fraction(period);
        }

        public bool update(float interval)
        {
            time += interval;
            if (time > period)
            {
                time = time % period;
                return true;
            }
            return false;
        }

        public float time;
        public float period;
    }

    public partial class Goal
    {
        public Goal()
        {
            type = 0;
            @object.set(null);
            nudge = new Vector(0.0f, 0.0f, 0.0f);
            point = new Vector(0.0f, 0.0f, 0.0f);
            throttle = 1.0f;
            kind = 0;
        }

        public int type;
        public Watcher<IObjRW> @object = new();
        public Vector nudge;
        public Vector point;
        public float throttle;
        public int kind;

        protected virtual void Destruct()
        {
            @object.Delete();
        }

        public void Delete() => Destruct();
    }

    public bool get_obstacle()
    {
        if (obstacle == 0)
        {
            return false;
        }
        return avoiding;
    }

    public bool has_user_zone;
    public PathfindManager.UserZone user_zone = new();
    public uint target;
    public PathfindManager.Avoidance avoidance = new();
    public float avoid_time;
    public Vector avoid_direction;
    public bool path_valid;
    public Vector destination;
    public IBehaviorManager? owner;
    public uint ship_type;
    public PathfindManager.Timer rays_timer = new();
    public float stop_distance_300;
    public Vector goal_position;
    public PathfindManager.Timer goal_timer = new();
    public PathfindManager.Goal goal = new();
    public bool ramp_nudge;
    public bool enabled;
    public int dock_id;
    public bool give_way;
    public bool avoid_obstacles;
    public uint obstacle;
    public bool avoiding;
    public PathfindRay rays = new();

    protected virtual void Destruct()
    {
        goal.Delete();
    }

    public void Delete() => Destruct();
}

public static partial class Globals
{
    public static float random_fraction(float scale)
    {
        return CRuntime.rand() * (1.0f / 32768.0f) * scale;
    }
}
