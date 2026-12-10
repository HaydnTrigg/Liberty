
namespace Liberty.Game.Common;
using static Liberty.Game.Common.TurnHelper_cpp;

public static partial class TurnHelper
{
    public static float clamped_dot(in Vector a, in Vector b)
    {
        return global::System.Math.Clamp(Vector.Dot(a, b), -1.0f, 1.0f);
    }

    public static Vector project(in Vector v, in Vector onto)
    {
        Vector a = normalized(v);
        Vector b = normalized(onto);
        return b * (v.Magnitude() * clamped_dot(a, b));
    }

    public static bool get_collision_time(float radius1, in Vector from1, in Vector to1, float radius2, in Vector from2, in Vector to2, ref float t)
    {
        Vector move1 = to1 - from1;
        Vector move2 = to2 - from2;
        Vector d = from2 - from1;
        Vector v = move2 - move1;
        float r = radius1 + radius2;
        float a = Vector.Dot(v, v);
        float b = 2.0f * Vector.Dot(v, d);
        float c = Vector.Dot(d, d);
        if (c <= r * r)
        {
            t = 0.0f;
            return true;
        }
        float disc = b * b - 4.0f * a * (c - r * r);
        if (disc >= 0.0f && a * a >= 0.01f)
        {
            float root = global::System.MathF.Sqrt(disc);
            float inv = 1.0f / (2.0f * a);
            float t1 = (root - b) * inv;
            float t2 = (-b - root) * inv;
            t = t1 > t2 ? t2 : t1;
            return t >= 0.0f;
        }
        t = -1.0f;
        return false;
    }

    public static float get_angle(IObjRW? from, IObjRW? to)
    {
        if (from == null || to == null)
        {
            return 0.0f;
        }
        Vector to_center = get_center(to);
        Vector from_center = get_center(from);
        return get_angle(from.get_orientation(), from_center, to_center);
    }

    public static float get_angle(IObjRW? obj, in Vector pos)
    {
        if (obj == null)
        {
            return 0.0f;
        }
        return get_angle(obj.get_orientation(), get_center(obj), pos);
    }

    public static float get_angle(in Matrix3 orient, in Vector to, in Vector from)
    {
        Vector d = normalized(to - from);
        return global::System.MathF.Abs(global::System.MathF.Acos(clamped_dot(d, orient.GetK())));
    }

    public static Matrix3 get_orientation(in Matrix3 orient, in Vector dir, in Vector up)
    {
        Vector k = -dir;
        Matrix3 result = default;
        if (k.MagnitudeSquared() < 0.0001f)
        {
            return result;
        }
        Vector i, j;
        k = normalized(k);
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in up))
        {
            Vector u = up;
            if (global::System.MathF.Abs(clamped_dot(u, k)) < 0.999f)
            {
                i = normalized(Vector.Cross(u, k));
                j = Vector.Cross(k, i);
                return new Matrix3(i.X, j.X, k.X, i.Y, j.Y, k.Y, i.Z, j.Z, k.Z);
            }
        }
        i = orient.GetI();
        j = orient.GetJ();
        float ci = clamped_dot(i, k);
        float cj = clamped_dot(j, k);
        if (global::System.MathF.Abs(cj) < 0.9999f)
        {
            j -= k * cj;
            j = normalized(j);
            i = normalized(Vector.Cross(j, k));
            if (Vector.Dot(i, orient.GetI()) < 0.0f)
            {
                i *= -1.0f;
                j = normalized(Vector.Cross(k, i));
            }
        }
        else
        {
            i -= k * ci;
            i = normalized(i);
            j = normalized(Vector.Cross(k, i));
            if (Vector.Dot(j, orient.GetJ()) < 0.0f)
            {
                i *= -1.0f;
                j *= -1.0f;
            }
        }
        return new Matrix3(i.X, j.X, k.X, i.Y, j.Y, k.Y, i.Z, j.Z, k.Z);
    }

    public static Matrix3 get_random_orientation(in Matrix3 orient, float cone_angle, float roll_angle)
    {
        Quaternion q = new Quaternion(orient);
        Quaternion r = new Quaternion(RandomVector(1.0f), cone_angle);
        Matrix3 result = new Matrix3(q * r);
        if (roll_angle > 0.0f)
        {
            Vector up = orient.GetJ();
            result = get_orientation(result, -result.GetK(), up);

            float angle = random_fraction(1.0f) < 0.5f ? -roll_angle : roll_angle;
            roll_orientation(ref result, angle);
        }
        else
        {
            Vector up = new Vector(0.0f, 1.0f, 0.0f);
            result = get_orientation(result, -result.GetK(), up);
        }
        return result;
    }

    public static Vector get_angular_throttle(in Matrix3 orientation, in Matrix3 target, ref float angle_out)
    {
        Matrix3 delta = target * orientation.Transpose();
        Quaternion q = new Quaternion(delta);

        float angle = 2.0f * global::System.MathF.Acos(global::System.Math.Clamp(q.W, -1.0f, 1.0f));

        Vector axis = new Vector(global::System.MathF.Asin(q.X), global::System.MathF.Asin(q.Y), global::System.MathF.Asin(q.Z));
        float length_squared = axis.MagnitudeSquared();
        if (length_squared > 1e-5f)
        {
            axis /= global::System.MathF.Sqrt(length_squared);
        }

        Vector throttle = Matrix3.TransposeMultiply(orientation, axis);
        float throttle_x = global::System.MathF.Abs(throttle.X);
        float throttle_y = global::System.MathF.Abs(throttle.Y);
        double biggest = throttle_x < throttle_y ? throttle_y : throttle_x;
        if (biggest > 0.001)
        {
            float scale = (float)(1.0 / biggest);
            throttle.X *= scale;
            throttle.Y *= scale;
        }
        if (global::System.MathF.Abs(throttle.Z) > 0.1f)
        {
            throttle.Z = throttle.Z > 0.0f ? 1.0f : -1.0f;
        }

        Vector result = orientation * throttle;
        if (angle > MathConstants.Pi)
        {
            result = -result;
            angle = 2.0f * MathConstants.Pi - angle;
        }
        else if (angle < -MathConstants.Pi)
        {
            result = -result;
            angle += 2.0f * MathConstants.Pi;
        }

        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref angle_out))
        {
            angle_out = angle;
        }
        return result;
    }

    public static Vector rotate(in Matrix3 orient, float x, float y, float z)
    {
        return orient * new Vector(x, y, z);
    }

    public static Vector get_turn_throttle(IObjRW? obj, Vector throttle, in Matrix3 target, float angle, float limit, bool roll)
    {
        if (obj == null)
        {
            return throttle;
        }

        Matrix3 orient = obj.get_orientation();
        Vector x = project(throttle, orient.GetI());
        Vector y = project(throttle, orient.GetJ());
        Vector z = project(throttle, orient.GetK());
        float angle_k = global::System.MathF.Acos(clamped_dot(target.GetK(), orient.GetK()));
        float angle_j = global::System.MathF.Acos(clamped_dot(target.GetJ(), orient.GetJ()));

        float max_throttle = 1.0f;
        Vector spin = Matrix3.TransposeMultiply(orient, obj.get_angular_velocity());
        spin.Z = 0.0f;
        float speed = spin.Magnitude();
        if (speed < 0.01f)
        {
            speed = 0.0f;
        }
        float t = get_time_to_accelerate_angularly(obj, 0.0f, 0.0f, speed, angle);
        float stop = get_angular_distance_travelled(obj, 0.0f, 0.0f, speed, t) * 0.98f;
        if (stop < 0.001f)
        {
            stop = 0.001f;
        }
        if (angle_k < stop)
        {
            max_throttle = angle == 0.0f ? 0.0f : obj.get_projected_axis_throttle_XY(angle);
        }

        float scale = angle_k < limit ? angle_k / limit : 1.0f;

        Vector current = new Vector(0.0f, 0.0f, 0.0f);
        obj.get_axis_throttle(ref current);
        float want = (x + y).Magnitude();
        Vector current_j = project(current, orient.GetJ());
        Vector current_i = project(current, orient.GetI());
        float length = (current_i + current_j).Magnitude();
        if (want + 0.4f > length && scale > length + 0.4f)
        {
            scale = length + 0.4f;
        }
        if (scale > max_throttle)
        {
            scale = max_throttle;
        }

        float roll_scale = 1.0f;
        if (roll)
        {
            if (z.MagnitudeSquared() > 0.01f)
            {
                z = normalized(z);
            }
            if (angle_j < MathConstants.Pi / 8)
            {
                float f = angle_j * (8.0f / MathConstants.Pi);
                roll_scale = f * f * 0.5f;
            }
            else
            {
                roll_scale = angle_j < MathConstants.Pi * 0.5f ? 0.5f : 1.0f;
            }
        }
        return (x + y) * scale + z * roll_scale;
    }

    public static bool is_aligned(in Vector dir, ref Matrix3 @out, float cosine, in Vector up)
    {
        if (dir.MagnitudeSquared() < 0.00001f)
        {
            return false;
        }
        Vector k = normalized(-dir);
        Vector u = !global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in up) ? up : new Vector(0.0f, 1.0f, 0.0f);
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref @out) && global::System.MathF.Abs(clamped_dot(k, u)) < cosine)
        {
            Vector i = normalized(Vector.Cross(u, k));
            @out.SetI(i);
            @out.SetJ(Vector.Cross(k, i));
            @out.SetK(k);
            return true;
        }
        return false;
    }

    public static Matrix3 get_level_orientation(in Matrix3 orient, in Vector dir, in Vector up)
    {
        Matrix3 level = default;
        if (is_aligned(dir, ref level, 0.999f, up))
        {
            Vector j = level.GetJ();
            return get_orientation(orient, dir, j);
        }
        return get_orientation(orient, dir, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
    }

    public static bool add_roll(ShipInfo? info, in Vector up, ref Matrix3 target, ref Vector throttle, bool check)
    {
        if ((info.get_type() & 0x30000) == 0)
        {
            return false;
        }

        Vector turn;
        if (check)
        {
            if (Vector.Dot(info.get_orientation().GetK(), target.GetK()) >= 0.98f)
            {
                return false;
            }
            turn = Matrix3.TransposeMultiply(info.get_orientation(), throttle);
        }
        else
        {
            turn = throttle;
        }

        bool rolled = false;
        Matrix3 orient = target;
        ref readonly Matrix3 ship = ref info.get_orientation();
        float c = global::System.MathF.Abs(Vector.Dot(ship.GetK(), up));
        float upright = Vector.Dot(ship.GetJ(), up);
        if (!(c > 0.999f || (upright < 0.0f && !info.is_player())))
        {
            rolled = true;

            float side = turn.Y;
            float roll = 0.0f;
            Matrix3 level = default;
            if (is_aligned(-ship.GetK(), ref level, LEVEL_COSINE, up))
            {
                Vector i = Matrix3.TransposeMultiply(ship, level.GetI());
                float along = -clamped_dot(i, normalized(new Vector(-turn.Y, turn.X, 0.0f)));
                roll = global::System.Math.Clamp(along * turn.Magnitude(), -1.0f, 1.0f);
            }

            float bank = 0.0f;
            float amount = global::System.MathF.Abs(roll);
            if (amount > 0.01f)
            {
                float t = 0.0f;
                info.ship.get_throttle(ref t);
                float abs_t = global::System.MathF.Abs(t);
                t = abs_t < 0.4f ? 0.4f : abs_t;
                bank = info.ship.get_max_bank_angle() * t * amount;
                if (roll < 0.0f)
                {
                    bank = -bank;
                }
            }
            float cosine = global::System.MathF.Cos(global::System.MathF.Abs(bank));

            if (global::System.MathF.Abs(Vector.Dot(ship.GetK(), up)) < 0.9999f && amount > 0.01f)
            {
                Vector side_i = normalized(Vector.Cross(up, ship.GetK()));
                float d = clamped_dot(normalized(side_i), ship.GetI());
                orient.SetI(side_i);
                orient.SetJ(normalized(Vector.Cross(ship.GetK(), side_i)));
                orient.SetK(ship.GetK());
                roll_orientation(ref orient, bank);
                float error = global::System.MathF.Acos(clamped_dot(orient.GetI(), ship.GetI()));

                float f = 0.0f;
                if (global::System.MathF.Abs(Vector.Dot(ship.GetJ(), up)) < 0.9999f)
                {
                    f = Vector.Dot(Vector.Cross(ship.GetJ(), up), ship.GetK());
                }

                bool flip = false;
                if (f > 0.0f && roll > 0.0f)
                {
                    flip = true;
                    side = 1.0f;
                }
                else if (f < 0.0f && roll < 0.0f)
                {
                    flip = true;
                    side = -1.0f;
                }
                else if (d > cosine)
                {
                    flip = true;
                }
                else
                {
                    side = f > 0.0f ? -1.0f : 1.0f;
                }

                float speed = info.ship.get_angular_speed_Z(1.0f);
                float range = info.ship.get_angular_distance_travelled(0.0f, speed, COAST_TIME);
                float z = get_roll_ratio(error, range) * side;
                turn.Z = flip ? z : -z;
            }
            else
            {
                turn.Z = -Vector.Dot(ship.GetI(), up);
                is_aligned(-ship.GetK(), ref orient, LEVEL_COSINE, up);
            }
        }

        Vector orient_j = orient.GetJ();
        target = get_orientation(info.get_orientation(), -target.GetK(), orient_j);
        throttle = rotate(info.get_orientation(), turn.X, turn.Y, turn.Z);
        return rolled;
    }

    public static bool is_within(ShipInfo? info, ShipInfo? other, float distance)
    {
        float d;
        if ((info.get_type() & 0x30000) != 0 && (other.get_type() & 0x30000) != 0)
        {
            float other_radius = other.get_radius();
            ref readonly Vector other_center = ref other.get_center();
            d = get_surface_distance(info, other_center, other_radius);
        }
        else
        {
            d = get_box_distance(info, other.get_ship());
        }
        return d <= distance;
    }

    public static bool is_reachable(ShipInfo? info, IObjRW? obj, float range)
    {
        return get_distance(info, obj) <= range;
    }

    public static float get_box_distance(ShipInfo? info, IObjRW? obj)
    {
        info.update_box();
        ref readonly Transform xform = ref info.get_transform();
        Vector dir = obj.get_position() - xform.Translation;
        dir.Normalize();
        Vector from = xform.Translation + dir * info.get_radius();
        Vector lo = default, hi = default;
        obj.get_archetype_extents(ref lo, ref hi);
        BoxExtents extents = default;
        extents.x0 = lo.X;
        extents.y0 = lo.Y;
        extents.z0 = lo.Z;
        extents.x1 = hi.X;
        extents.y1 = hi.Y;
        extents.z1 = hi.Z;
        Vector hit = default;
        bool inside = false;
        if (intersect_box(from, dir, obj.get_transform(), extents, ref hit, ref inside) != 1)
        {
            float radius = 0.0f;
            Vector center = default;
            obj.get_physical_radius(ref radius, ref center);
            return fast_length(center - xform.Translation);
        }
        if (inside)
        {
            return 0.0f;
        }
        return fast_length(hit - from);
    }

    public static void get_box_corners(in Transform xform, in Vector lo, in Vector hi, global::System.Span<Vector> corners)
    {
        corners[0] = xform.RotateTranslate(new Vector(lo.X, lo.Y, lo.Z));
        corners[1] = xform.RotateTranslate(new Vector(lo.X, lo.Y, hi.Z));
        corners[2] = xform.RotateTranslate(new Vector(lo.X, hi.Y, lo.Z));
        corners[3] = xform.RotateTranslate(new Vector(lo.X, hi.Y, hi.Z));
        corners[4] = xform.RotateTranslate(new Vector(hi.X, lo.Y, lo.Z));
        corners[5] = xform.RotateTranslate(new Vector(hi.X, lo.Y, hi.Z));
        corners[6] = xform.RotateTranslate(new Vector(hi.X, hi.Y, lo.Z));
        corners[7] = xform.RotateTranslate(new Vector(hi.X, hi.Y, hi.Z));
    }

    public static float get_distance(ShipInfo? info, IObjRW? obj)
    {
        uint type = 0;
        obj.get_type(ref type);
        if (((info.get_type() & 0x30000) != 0 && (type & 0x30000) != 0) || (type & 0x207) != 0)
        {
            float radius = 0.0f;
            Vector center = default;
            obj.get_physical_radius(ref radius, ref center);
            return get_surface_distance(info, center, radius);
        }
        return get_box_distance(info, obj);
    }

    public static float get_distance(ShipInfo? info, ShipInfo? other)
    {
        if ((info.get_type() & 0x30000) != 0 && (other.get_type() & 0x30000) != 0)
        {
            float other_radius = other.get_radius();
            ref readonly Vector other_center = ref other.get_center();
            return get_surface_distance(info, other_center, other_radius);
        }
        return get_box_distance(info, other.get_ship());
    }

    public static float get_clearance(ShipInfo? info, in Vector pos)
    {
        return (info.get_center() - pos).Magnitude() - info.get_radius();
    }

    public static float get_distance(in Vector a, in Vector b)
    {
        return (a - b).Magnitude();
    }

    public static bool is_closing(ShipInfo? info, ShipInfo? other, float cosine)
    {
        Vector other_heading = other.get_heading();
        Vector info_heading = info.get_heading();
        float heading = Vector.Dot(info_heading, other_heading);
        Vector other_center = other.get_center();
        Vector info_center = info.get_center();
        Vector to = normalized(info_center - other_center);
        return heading > 0.0f && clamped_dot(to, other.get_heading()) < cosine;
    }

    public static bool is_facing(ShipInfo? info, IObjRW? obj, float cosine)
    {
        Vector obj_heading = get_heading(obj);
        Vector info_heading = info.get_heading();
        float heading = Vector.Dot(info_heading, obj_heading);
        Vector obj_center = get_center(obj);
        Vector info_center = info.get_center();
        Vector to = normalized(info_center - obj_center);
        return heading > 0.0f && clamped_dot(to, get_heading(obj)) < cosine;
    }

    public static bool is_clear(in Vector pos, IObjRW? obj, float cosine)
    {
        Vector dir = normalized(pos - get_center(obj));
        return clamped_dot(dir, get_heading(obj)) < cosine;
    }

    public static Vector get_away_direction(ShipInfo? info, IObjRW? obj)
    {
        Vector result = new Vector(0.0f, 0.0f, 0.0f);
        if (obj == null)
        {
            return result;
        }
        float radius = 0.0f;
        Vector center = default;
        obj.get_physical_radius(ref radius, ref center);
        Vector dir = info.ship.get_transform().InverseRotateTranslate(center);
        float d2 = dir.MagnitudeSquared();
        if (fast_inv_sqrt(d2) * d2 < 0.00001f)
        {
            return new Vector(1.0f, 0.0f, 0.0f);
        }
        Vector lo = default, hi = default;
        obj.get_archetype_extents(ref lo, ref hi);
        float width = ((hi.X - lo.X) + (hi.Z - lo.Z)) * 0.5f;
        float height = hi.Y - lo.Y;
        if (width / height > 2.0f)
        {
            dir.X *= 0.3f;
            dir.Normalize();
        }
        if (height / width > 2.0f)
        {
            dir.Y *= 0.3f;
            dir.Normalize();
        }
        result = new Vector(-dir.X, -dir.Y, 0.0f);
        result.Normalize();
        return info.ship.get_transform().Rotate(result);
    }

    public static float get_time_to_accelerate(IObjRW? obj, float throttle, float speed, float max_speed, int thrust_type)
    {
        if (obj == null)
        {
            return 0.0f;
        }
        if (speed < 0.0f)
        {
            speed = 0.0f;
        }
        if (max_speed < 0.0f)
        {
            max_speed = 0.0f;
        }
        if (speed == 0.0f && throttle == 0.0f)
        {
            return 0.0f;
        }
        if (speed < 0.001f)
        {
            speed = 0.0f;
        }
        return obj.get_time_to_accelerate(throttle, speed, max_speed, (IObject.ThrustEquipType)thrust_type);
    }

    public static float get_distance_travelled(IObjRW? obj, float throttle, float speed, float time, int thrust_type)
    {
        if (obj == null || time < 0.0f)
        {
            return 0.0f;
        }
        if (speed < 0.001f)
        {
            speed = 0.0f;
        }
        return obj.get_distance_travelled(throttle, speed, time, (IObject.ThrustEquipType)thrust_type);
    }

    public static float get_angular_distance_travelled(IObjRW? obj, float a, float b, float speed, float time)
    {
        if (obj == null || time <= 0.0f)
        {
            return 0.0f;
        }
        if (speed < 0.001f)
        {
            speed = 0.0f;
        }
        return obj.get_angular_distance_travelled(a, b, speed, time);
    }

    public static float get_acceleration_distance(IObjRW? obj, float speed, int thrust_type)
    {
        if (obj == null)
        {
            return 0.0f;
        }
        IObject.ThrustEquipType thrust = (IObject.ThrustEquipType)thrust_type;
        float top_speed = obj.get_speed(1.0f, thrust) - 1.0f;
        float max_speed = top_speed < 0.0f ? 0.0f : top_speed;
        if (max_speed < speed)
        {
            return 0.0f;
        }
        if (speed < 0.001f)
        {
            speed = 0.0f;
        }
        float time = get_time_to_accelerate(obj, 1.0f, speed, max_speed, thrust_type);
        return obj.get_distance_travelled(1.0f, speed, time, thrust);
    }

    public static float get_stop_distance(IObjRW? obj, float speed)
    {
        if (obj == null || speed < 0.001f)
        {
            return 0.0f;
        }
        return obj.get_distance_travelled(0.0f, speed, COAST_TIME, IObject.ThrustEquipType.ThrustEquipType_Normal);
    }

    public static float get_speed(IObjRW? obj, float throttle, int thrust_type)
    {
        if (obj == null)
        {
            return 0.0f;
        }
        return obj.get_speed(throttle, (IObject.ThrustEquipType)thrust_type);
    }

    public static float get_turn_speed(IObjRW? obj, float a, float b)
    {
        if (obj == null)
        {
            return 0.0f;
        }
        return obj.get_angular_speed_XY(a, b);
    }

    public static float get_turn_speed_z(IObjRW? obj, float throttle, float arg2)
    {
        if (obj == null)
        {
            return 0.0f;
        }
        return obj.get_angular_speed_Z(throttle);
    }

    public static float get_projected_throttle(IObjRW? obj, float speed, int thrust_type)
    {
        if (obj == null)
        {
            return 0.0f;
        }
        return obj.get_projected_throttle(speed, (IObject.ThrustEquipType)thrust_type);
    }

    public static float get_projected_turn_throttle(IObjRW? obj, float speed)
    {
        if (obj == null)
        {
            return 0.0f;
        }
        return obj.get_projected_axis_throttle_XY(speed);
    }

    public static float get_coast_speed(IObjRW? obj, float distance)
    {
        if (obj == null || distance == 0.0f)
        {
            return 0.0f;
        }
        return obj.get_initial_speed_to_coast_distance(distance, true);
    }

    public static float get_approach_throttle(IObjRW? obj, in Vector pos, float turn_speed, float speed)
    {
        float result = 1.0f;
        float radius = 0.0f;
        Vector center = default;
        obj.get_physical_radius(ref radius, ref center);
        Transform xform = obj.get_transform();
        xform.Translation = center;
        Vector d = pos - xform.Translation;
        float distance = fast_length(d);
        float radius_range = radius * 5.0f;
        float range = radius_range < 100.0f ? 100.0f : radius_range;
        if (distance > 0.01f && distance < range)
        {
            d.Normalize();
            if (turn_speed == 0.0f)
            {
                turn_speed = obj.get_angular_speed_XY(0.0f, 1.0f);
            }
            if (speed == 0.0f)
            {
                speed = obj.get_speed(1.0f, IObject.ThrustEquipType.ThrustEquipType_Normal);
            }
            float circle = speed / turn_speed;
            if (circle > 0.01f)
            {
                Vector right = xform.RotateTranslate(new Vector(circle, 0.0f, 0.0f));
                Vector left = xform.RotateTranslate(new Vector(-circle, 0.0f, 0.0f));
                float to_left = fast_length(pos - left);
                float to_right = fast_length(pos - right);
                float inner = to_left < to_right ? to_left : to_right;
                if (inner < circle)
                {
                    float limit = inner * turn_speed;
                    float along = Vector.Dot(-xform.Orientation.GetK(), d);
                    float f = along < 0.0f ? 0.0f : along;
                    result = f * f * limit / speed;
                }
            }
        }
        return result;
    }

    public static float get_radius(IObjRW? obj)
    {
        float radius = 1.0f;
        Vector center = default;
        obj.get_physical_radius(ref radius, ref center);
        float range = 0.0f;
        obj.get_atmosphere_range(ref range);
        return range < radius ? radius : range;
    }

    public static float get_radius(ShipInfo? info)
    {
        float radius = info.get_radius();
        float range = 0.0f;
        info.ship.get_atmosphere_range(ref range);
        return range < radius ? radius : range;
    }

    public static Vector get_center(IObjRW? obj)
    {
        if (obj != null)
        {
            float radius = 0.0f;
            Vector center = default;
            if (obj.get_physical_radius(ref radius, ref center) == 0)
            {
                return center;
            }
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public static Vector get_heading(IObjRW? obj)
    {
        if (obj != null)
        {
            return -obj.get_orientation().GetK();
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public static float get_current_speed(IObjRW? obj)
    {
        if (obj != null)
        {
            return obj.get_velocity().Magnitude();
        }
        return 0.0f;
    }

    public static ref readonly Matrix3 get_orientation(IObjRW? obj)
    {
        return ref obj.get_orientation();
    }

    public static uint get_dock_flags(IObjRW? obj)
    {
        uint type = 0;
        if (obj != null && obj.get_type(ref type) == 0)
        {
            return type;
        }
        return 0;
    }
}

public static partial class Globals
{
    public static Vector normalized(in Vector v)
    {
        Vector n = v;
        float length = n.Magnitude();
        if (length > 0.01f)
        {
            n /= length;
        }
        else
        {
            n = new Vector(0.0f, 0.0f, 0.0f);
        }
        return n;
    }
}

internal static partial class TurnHelper_cpp
{
    internal const float COAST_TIME = 1000.0f;
    internal const float LEVEL_COSINE = 0.707f;

    internal static float get_time_to_accelerate_angularly(IObjRW? obj, float from, float to, float speed, float angle)
    {
        if (obj == null)
        {
            return 0.0f;
        }
        if (angle < 0.0f)
        {
            angle = 0.0f;
        }
        if (speed < 0.001f)
        {
            speed = 0.0f;
        }
        return obj.get_time_to_accelerate_angularly(from, to, speed, angle);
    }

    internal static void roll_orientation(ref Matrix3 m, float angle)
    {
        float c = global::System.MathF.Cos(angle);
        float s = global::System.MathF.Sin(angle);
        for (int row = 0; row < 3; row++)
        {
            float x = m[row, 0];
            m[row, 0] = x * c + m[row, 1] * s;
            m[row, 1] = m[row, 1] * c - x * s;
        }
    }

    internal static float get_roll_ratio(float error, float range)
    {
        range += MathConstants.Pi * 0.1f;
        float z = 1.0f;
        if (error < range)
        {
            z = error / range;
            z = z * z;
        }
        if (z < 0.005f)
        {
            z = 0.0f;
        }
        return z;
    }

    internal static float get_surface_distance(ShipInfo? info, in Vector center, float radius)
    {
        float d2 = (info.get_center() - center).MagnitudeSquared();
        float d = fast_inv_sqrt(d2) * d2 - (info.get_radius() + radius);
        return d < 0.0f ? 0.0f : d;
    }
}
