
namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using System.IO;
using static System.FormattableString;
using static Liberty.Game.Content.ConditionsDistance_cpp;

public partial class Cnd_CmpToPlane
{
    public override void read(INI_Reader ini)
    {
        if (string.Equals("inside", ini.get_value_string(0), StringComparison.OrdinalIgnoreCase))
        {
            outside = false;
        }
        else if (string.Equals("outside", ini.get_value_string(0), StringComparison.OrdinalIgnoreCase))
        {
            outside = true;
        }

        @object = ini.get_value_string(1);
        normal.X = ini.get_value_float(2);
        normal.Y = ini.get_value_float(3);
        normal.Z = ini.get_value_float(4);
        offset = ini.get_value_float(5);
    }

    public override void activate()
    {
        object_id = mission.find_ship_id(@object);
    }

    public override bool test(int @event, object? data)
    {
        if (!IsInSpace(mission))
        {
            return false;
        }

        if (IsNullID(object_id))
        {
            object_id = mission.find_ship_id(@object);
        }

        Vector location = default;
        Matrix3 orientation = default;

        if (!IsNullID(object_id) && Pub.SpaceObj.GetLocation(object_id, ref location, ref orientation))
        {
            float d = Vector.Dot(normal, location) + offset;

            return (d < 0.0f && !outside) || (d > 0.0f && outside);
        }
        return false;
    }
}

public partial class Cnd_DistCircle
{
    public override void read(INI_Reader ini)
    {
        @object = ini.get_value_string(0);
        circle = ini.get_value_string(1);
    }

    public override void activate()
    {
        Matrix3 orientation = default;

        circle_id = Pub.GetNicknameId(circle);
        Pub.SpaceObj.GetLocation(circle_id, ref center, ref orientation);
        normal = orientation * new Vector(0.0f, 0.0f, -1.0f);
        normal.Normalize();
        plane = -Vector.Dot(normal, center);
        Pub.SpaceObj.GetRadius(circle_id, ref radius, ref center);

        uint ship = mission.find_ship_id(@object);
        if (!IsNullID(ship))
        {
            Pub.SpaceObj.GetLocation(ship, ref last, ref orientation);
        }
    }

    public override bool test(int @event, object? data)
    {
        bool result = false;
        uint ship = mission.find_ship_id(@object);

        if (IsInSpace(mission) && !IsNullID(ship))
        {
            Vector location = default;
            Matrix3 orientation = default;

            if (Pub.SpaceObj.GetLocation(ship, ref location, ref orientation))
            {
                float denominator = (location.X - last.X) * normal.X + (location.Y - last.Y) * normal.Y +
                    (location.Z - last.Z) * normal.Z;

                if (denominator != 0.0f)
                {
                    float t = (location.X * normal.X + location.Y * normal.Y + location.Z * normal.Z + plane) /
                        denominator;
                    Vector direction = location - last;

                    direction.Normalize();
                    if (0.0f < t && t < 1.0f && Vector.Dot(normal, direction) > 0.0f &&
                        (center - location).Magnitude() < radius)
                    {
                        result = true;
                    }
                }
                last = location;
            }
        }
        return result;
    }
}

public partial class Cnd_DistShip
{
    public override void read(INI_Reader ini)
    {
        ReadSide(ini, ref inside);
        @object = ini.get_value_string(1);
        other_object = ini.get_value_string(2);

        distance = ini.get_value_float(3);
        if (distance > 0.0f)
        {
            distance = distance * distance;
        }

        if (!ini.is_value_empty(4) && ini.get_value_float(4) > 0.0f)
        {
            duration = ini.get_value_float(4);
        }

        ReadTick(ini, 5, ref tick);
    }

    public override void activate()
    {
        if (@object.Length != 0)
        {
            object_id = mission.find_object_id(@object);
        }
        if (other_object.Length != 0)
        {
            other_object_id = mission.find_object_id(other_object);
        }
        time_left = duration;
        last = 0.0f;
    }

    public override bool test(int @event, object? data)
    {
        if (data == null || !IsInSpace(mission))
        {
            return false;
        }

        object_id = mission.find_object_id(@object);

        Vector location = default;
        Matrix3 orientation = default;

        if (IsNullID(object_id) || !Pub.SpaceObj.GetLocation(object_id, ref location, ref orientation))
        {
            return false;
        }

        other_object_id = mission.find_object_id(other_object);

        Vector other_location = default;

        if (IsNullID(other_object_id) || !Pub.SpaceObj.GetLocation(other_object_id, ref other_location, ref orientation))
        {
            return false;
        }

        uint system = 0;
        uint other_system = 0;

        Pub.SpaceObj.GetSystem(object_id, ref system);
        Pub.SpaceObj.GetSystem(other_object_id, ref other_system);
        if (system != other_system)
        {
            return false;
        }

        return CountDistance((location - other_location).MagnitudeSquared(), inside, distance, tick,
            (float)data!, ref last, ref time_left, duration);
    }

    public override void save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"Cnd_DistShip = {time_left:F6}, {last:F6}"));
    }

    public override void load(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("Cnd_DistShip"))
            {
                time_left = ini.get_value_float(0);
                last = ini.get_value_float(1);
            }
        }
    }
}

public partial class Cnd_DistVec
{
    public override void read(INI_Reader ini)
    {
        ReadSide(ini, ref inside);
        @object = ini.get_value_string(1);
        position.X = ini.get_value_float(2);
        position.Y = ini.get_value_float(3);
        position.Z = ini.get_value_float(4);

        distance = ini.get_value_float(5);
        if (!(distance <= 0.0f))
        {
            distance = distance * distance;
        }

        if (!ini.is_value_empty(6) && ini.get_value_float(6) >= 0.0f)
        {
            duration = ini.get_value_float(6);
        }

        ReadTick(ini, 7, ref tick);
    }

    public override void activate()
    {
        if (@object.Length != 0)
        {
            object_id = mission.find_ship_id(@object);
        }
        time_left = duration;
        last = 0.0f;
    }

    public override bool test(int @event, object? data)
    {
        if (data == null || !IsInSpace(mission))
        {
            return false;
        }

        object_id = mission.find_object_id(@object);

        Vector location = default;
        Matrix3 orientation = default;

        if (IsNullID(object_id) || !Pub.SpaceObj.GetLocation(object_id, ref location, ref orientation))
        {
            return false;
        }

        return CountDistance(SquaredDistance(location, position), inside, distance, tick, (float)data!,
            ref last, ref time_left, duration);
    }

    public override void save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"Cnd_DistVec = {time_left:F6}, {last:F6}"));
    }

    public override void load(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("Cnd_DistVec"))
            {
                time_left = ini.get_value_float(0);
                last = ini.get_value_float(1);
            }
        }
    }
}

public partial class Cnd_DistVecLbl
{
    public override void read(INI_Reader ini)
    {
        ReadSide(ini, ref inside);
        any = string.Equals(ini.get_value_string(1), "any", StringComparison.OrdinalIgnoreCase);
        label.id = CreateID(ini.get_value_string(2));
        position.X = ini.get_value_float(3);
        position.Y = ini.get_value_float(4);
        position.Z = ini.get_value_float(5);

        distance = ini.get_value_float(6);
        if (!(distance <= 0.0f))
        {
            distance = distance * distance;
        }

        if (!ini.is_value_empty(7) && ini.get_value_float(7) >= 0.0f)
        {
            duration = ini.get_value_float(7);
        }
    }

    public override void activate()
    {
        time_left = duration;
    }

    public bool test_any(float time)
    {
        for (LinkedListNode<uint>? it = mission.label_objects.First(label.id); it != null; it = it.Next)
        {
            Vector location = default;
            Matrix3 orientation = default;

            if (Pub.SpaceObj.GetLocation(it.Value, ref location, ref orientation))
            {
                float dist = SquaredDistance(location, position);

                if ((inside && dist < distance) || (!inside && dist > distance))
                {
                    time_left -= time;
                    if (time_left <= 0.0f)
                    {
                        return true;
                    }
                }
                else
                {
                    time_left = duration;
                }
            }
        }
        return false;
    }

    public bool test_all(float time)
    {
        int count = 0;
        for (LinkedListNode<uint>? it = mission.label_objects.First(label.id); it != null; it = it.Next)
        {
            Vector location = default;
            Matrix3 orientation = default;

            if (Pub.SpaceObj.GetLocation(it.Value, ref location, ref orientation))
            {
                float dist = SquaredDistance(location, position);

                if ((inside && dist < distance) || (!inside && dist > distance))
                {
                    count++;
                }
            }
        }

        if (count == mission.label_objects.Count(label.id))
        {
            time_left -= time;
            return time_left <= 0.0f;
        }

        time_left = duration;
        return false;
    }

    public override bool test(int @event, object? data)
    {
        if (data == null || !IsInSpace(mission))
        {
            return false;
        }

        float time = (float)data!;
        return any ? test_any(time) : test_all(time);
    }

    public override void save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"Cnd_DistVecLbl = {time_left:F6}"));
    }

    public override void load(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("Cnd_DistVecLbl"))
            {
                time_left = ini.get_value_float(0);
            }
        }
    }
}

public partial class Cnd_TetherBroke
{
    public override void read(INI_Reader ini)
    {
        ship = ini.get_value_string(0);
        other_ship = ini.get_value_string(1);

        distance = ini.get_value_float(2);
        if (distance > 0.0f)
        {
            distance = distance * distance;
        }

        duration = ini.get_value_float(3);

        if (!ini.is_value_empty(4))
        {
            inner_distance = ini.get_value_float(4);
            if (!(inner_distance < 0.0f))
            {
                inner_distance = inner_distance * inner_distance;
            }
        }
    }

    public override void activate()
    {
        time_apart = 0.0f;
        last_distance = 0.0f;
        last_time = 0.0f;
        ship_id = mission.find_ship_id(ship);
        other_ship_id = mission.find_ship_id(other_ship);
    }

    public override bool test(int @event, object? data)
    {
        bool result = false;

        if (!IsInSpace(mission))
        {
            return false;
        }

        ship_id = mission.find_ship_id(ship);
        other_ship_id = mission.find_ship_id(other_ship);

        if (!IsNullID(ship_id) && !IsNullID(other_ship_id))
        {
            float dist = GetDistanceSquared(ship_id, other_ship_id);
            ShipTetherMessage? tether = (ShipTetherMessage?)data;

            if (tether != null && ship_id == tether.ship && other_ship_id == tether.@object)
            {
                tethered = true;
            }

            if (tethered && distance <= dist)
            {
                float time = mission.script_time;
                float elapsed = last_time == 0.0f ? 0.0f : time - last_time;

                last_time = time;

                float change = last_distance == 0.0f ? 0.0f : dist - last_distance;

                last_distance = dist;
                if (inner_distance <= dist || (inner_distance > dist && change >= 0.0f))
                {
                    time_apart += elapsed;
                    if (time_apart >= duration)
                    {
                        result = true;
                    }
                }
            }

            if (!tethered)
            {
                time_apart = 0.0f;
            }
        }
        return result;
    }

    public override void save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"Cnd_TetherBroke = {time_apart:F6}, {last_distance:F6}"));
    }

    public override void load(INI_Reader ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("Cnd_TetherBroke"))
            {
                time_apart = ini.get_value_float(0);
                last_distance = ini.get_value_float(1);
            }
        }
    }
}

public partial class Cnd_InTradelane
{
    public override void read(INI_Reader ini)
    {
        in_lane = ini.get_value_bool(0);
        @object = ini.get_value_string(1);
    }

    public override bool test(int @event, object? data)
    {
        if (FindPlayer(mission.owner_client) == null || mission.owner_player.ship == null)
        {
            return false;
        }

        NpcDirectives? ship;

        if (string.Equals(PLAYER_NICKNAME, @object, StringComparison.OrdinalIgnoreCase))
        {
            ship = mission.owner_player.ship;
        }
        else
        {
            ship = mission.find_ship(@object);
        }

        return ship != null && ship.in_trade_lane() == in_lane;
    }
}

public partial class Cnd_InZone
{
    public override void read(INI_Reader ini)
    {
        inside = ini.get_value_bool(0);
        @object = ini.get_value_string(1);

        if (!ini.is_value_empty(2))
        {
            if (string.Equals(ini.get_value_string(2), "OBJECT_ZONE", StringComparison.OrdinalIgnoreCase))
            {
                zone_type = ZoneProperties.DENSITY;
            }
            else if (string.Equals(ini.get_value_string(2), "EXCLUSION_ZONE", StringComparison.OrdinalIgnoreCase))
            {
                zone_type = ZoneProperties.EXCLUSION;
            }
            else if (string.Equals(ini.get_value_string(2), "NEBULA_ZONE", StringComparison.OrdinalIgnoreCase))
            {
                zone_type = ZoneProperties.NEBULA;
            }
            else if (string.Equals(ini.get_value_string(2), "DUST_ZONE", StringComparison.OrdinalIgnoreCase))
            {
                zone_type = ZoneProperties.SPACEDUST;
            }
        }
    }

    public override void activate()
    {
        object_id = mission.find_object_id(@object);
    }

    public override bool test(int @event, object? data)
    {
        if (FindPlayer(mission.owner_client) == null || mission.owner_player.ship == null)
        {
            return false;
        }

        object_id = mission.find_ship_id(@object);
        if (IsNullID(object_id))
        {
            return false;
        }

        SystemInfo? info = mission.owner_player.get_system();
        if (info == null)
        {
            return false;
        }

        Vector location = default;
        Matrix3 orientation = default;

        if (!Pub.SpaceObj.GetLocation(object_id, ref location, ref orientation))
        {
            return false;
        }

        global::System.Span<uint> zones = stackalloc uint[8];
        uint count = 0;

        Pub.System.InZones(info.get_id(), location, 0.0f, zones, 8, ref count);

        bool in_zone = false;

        for (uint i = 0; i < count; i++)
        {
            ZoneProperties properties = ZoneProperties.NONE;

            Pub.Zone.GetProperties(zones[(int)i], ref properties);
            if ((properties & zone_type) != 0)
            {
                in_zone = true;
            }
        }

        return in_zone == inside || (!inside && zone_type == ZoneProperties.NONE);
    }
}

internal static partial class ConditionsDistance_cpp
{
    public enum Tick
    {
        TICK_ALWAYS = 0,
        TICK_TOWARDS = 1,
        TICK_AWAY = 2,
    }

    internal static void ReadTick(INI_Reader ini, uint index, ref int tick)
    {
        if (!ini.is_value_empty(index))
        {
            if (string.Equals(ini.get_value_string(index), "TICK_AWAY", StringComparison.OrdinalIgnoreCase))
            {
                tick = (int)Tick.TICK_AWAY;
            }
            else if (string.Equals(ini.get_value_string(index), "TICK_TOWARDS", StringComparison.OrdinalIgnoreCase))
            {
                tick = (int)Tick.TICK_TOWARDS;
            }
            else if (string.Equals(ini.get_value_string(index), "TICK_ALWAYS", StringComparison.OrdinalIgnoreCase))
            {
                tick = (int)Tick.TICK_ALWAYS;
            }
        }
    }

    internal static void ReadSide(INI_Reader ini, ref bool inside)
    {
        string? side = ini.get_value_string(0);

        if (string.Equals(side, "inside", StringComparison.OrdinalIgnoreCase))
        {
            inside = true;
        }
        else if (string.Equals(side, "outside", StringComparison.OrdinalIgnoreCase))
        {
            inside = false;
        }
    }

    internal static bool CountDistance(float dist, bool inside, float distance, int tick, float time, ref float last, ref float time_left, float duration)
    {
        if (inside ? dist < distance : dist > distance)
        {
            float change = dist - last;

            last = dist;
            if (tick == (int)Tick.TICK_ALWAYS || (change <= 0.0f && tick == (int)Tick.TICK_TOWARDS) || (change >= 0.0f && tick == (int)Tick.TICK_AWAY))
            {
                time_left -= time;
            }
            return time_left <= 0.0f;
        }

        time_left = duration;
        return false;
    }

    internal static bool IsInSpace(MissionBase? mission)
    {
        return FindPlayer(mission.owner_client) != null && mission.owner_player.ship != null &&
            mission.owner_player.get_system() != null;
    }

    internal static float SquaredDistance(in Vector a, in Vector b)
    {
        float dx = a.X - b.X;
        float dy = a.Y - b.Y;
        float dz = a.Z - b.Z;

        return dx * dx + dy * dy + dz * dz;
    }
}
