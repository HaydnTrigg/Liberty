global using static Liberty.Game.Content.ContentBase_h;

namespace Liberty.Game.Content;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;

public partial interface MissionOwner
{
    void mission_event(int @event, int state, uint mission);
}

public partial class MissionCreateParms : Pub.Controller.CreateParms
{
    public uint client;
    public MissionOwner? owner;
}

public partial class GenericMissionCreateParms : MissionCreateParms
{
    public string file { get; set => field = CutText(value, MaxLongNameLength); } = "";
}

public interface RefCounted
{
    int refCount { get; set; }

    void Delete()
    {
    }

    void AddRef()
    {
        ++refCount;
    }

    void Release()
    {
        if (--refCount == 0)
        {
            Delete();
        }
    }
}

public sealed class RefPtr<T> : global::System.IDisposable where T : class, RefCounted
{
    public RefPtr()
    {
    }

    public RefPtr(T? p)
    {
        @object = p;
        @object?.AddRef();
    }

    public void Dispose() => release();

    public void release()
    {
        if (@object != null)
        {
            @object.Release();
            @object = null;
        }
    }

    public void CopyFrom<U>(RefPtr<U> other) where U : class, T
    {
        if (@object != other.@object)
        {
            release();
            @object = other.@object;
            @object!.AddRef();
        }
    }

    public void Assign(RefPtr<T> other)
    {
        release();
        @object = other.@object;
        @object?.AddRef();
    }

    public void CopyFrom(T? other)
    {
        if (@object != other)
        {
            release();
            @object = other;
            @object?.AddRef();
        }
    }

    public T? @object;
}

public partial class VectorSet<T> : List<T>
{
    public VectorSet()
    {
    }

    public VectorSet(IEnumerable<T> values)
        : base(values)
    {
    }

    public void AddUnique(T value)
    {
        if (!Contains(value))
        {
            Add(value);
        }
    }

    public void AddUnique(IEnumerable<T> values)
    {
        foreach (T value in values)
        {
            AddUnique(value);
        }
    }
}

public partial class weighted_list<T> : List<(T Value, float Weight)>
{
    public int Pick()
    {
        float sum = 0.0f;
        foreach ((T Value, float Weight) entry in this)
        {
            sum += entry.Weight;
        }
        if (sum == 0.0f)
        {
            return -1;
        }

        float pick = GameRandom.NextSingle() * sum;
        sum = 0.0f;
        for (int index = 0; index < Count; index++)
        {
            sum += this[index].Weight;
            if (pick <= sum)
            {
                return index;
            }
        }
        return -1;
    }
}

public partial class CountedSet<K> where K : notnull
{
    private readonly Dictionary<K, int> counts = new();

    public int Count => counts.Count;

    public bool Contains(K key) => counts.ContainsKey(key);

    public void Use(K key)
    {
        counts[key] = counts.GetValueOrDefault(key) + 1;
    }

    public int Release(K key)
    {
        if (!counts.TryGetValue(key, out int count))
        {
            return 0;
        }
        count--;
        if (count == 0)
        {
            counts.Remove(key);
        }
        else
        {
            counts[key] = count;
        }
        return count;
    }
}

public sealed partial class NamedValue
{
    public string? name { get; init; }
    public int value { get; init; }
}

public partial class GuideWaypoint
{
    public GuideWaypoint()
    {
        kind = 1;
        start_ring = 0;
        end_ring = 0;
    }

    public GuideWaypoint(in Vector from, in Vector to)
    {
        kind = 1;
        start = from;
        end = to;
        start_ring = 0;
        end_ring = 0;
    }

    public int kind;
    public Vector start;
    public Vector end;
    public uint start_ring;
    public uint end_ring;

    public GuideWaypoint Clone()
    {
        GuideWaypoint copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(GuideWaypoint other)
    {
        kind = other.kind;
        start = other.start;
        end = other.end;
        start_ring = other.start_ring;
        end_ring = other.end_ring;
    }
}

public static partial class Globals
{
    public const uint ALL_OBJECTS = 0;
    public const float REP_HOSTILE_MAXIMUM = -1.0f;
    public const float REP_HOSTILE = -0.6f;
    public const float ATTITUDE_NEUTRAL_MIN = -0.2f;
    public const float REP_NEUTRAL = 0.0f;
    public const float ATTITUDE_NEUTRAL_MAX = 0.2f;
    public const float REP_FRIENDLY = 0.6f;
    public const float REP_FRIEND_MAXIMUM = 1.0f;
    public const float DIFFICULTY_MIN = 0.0f;
    public const float DIFFICULTY_MAX = 100.0f;

    public static float ClampDifficulty(float difficulty)
    {
        if (difficulty < DIFFICULTY_MIN)
        {
            return DIFFICULTY_MIN;
        }
        if (difficulty > DIFFICULTY_MAX)
        {
            return DIFFICULTY_MAX;
        }
        return difficulty;
    }

    public static readonly uint SHIPCLASS_FIGHTERS = CreateID("fighters");
    public static readonly uint SHIPCLASS_LARGE_SHIPS = CreateID("large_ships");
    public static readonly uint SHIPCLASS_FIGHTER = CreateID("fighter");
    public static readonly uint SHIPCLASS_FREIGHTER = CreateID("freighter");
    public static readonly uint SHIPCLASS_CLASS_FIGHTER = CreateID("class_fighter");
    public static readonly uint SHIPCLASS_CAN_USE_BERTHS = CreateID("can_use_berths");
    public static readonly uint SHIPCLASS_CAN_USE_SMALL_MOORS = CreateID("can_use_small_moors");
    public static readonly uint SHIPCLASS_CAN_USE_MEDIUM_MOORS = CreateID("can_use_medium_moors");
    public static readonly uint SHIPCLASS_CAN_USE_LARGE_MOORS = CreateID("can_use_large_moors");

    public static uint NextTimerId()
    {
        return ContentModule.Current.g_next_timer_id++;
    }

    public static VectorSet<uint> Intersection(VectorSet<uint> a, VectorSet<uint> b)
    {
        VectorSet<uint> result = new();
        foreach (uint value in a)
        {
            if (b.Contains(value))
            {
                result.AddUnique(value);
            }
        }
        return result;
    }

    public static double RandomFraction()
    {
        return GameRandom.NextSingle();
    }

    public static bool RandomChance(float chance)
    {
        return GameRandom.NextSingle() < chance;
    }

    public static float RandomBetween(float lo, float hi)
    {
        return GameRandom.NextSingle(lo, hi);
    }

    public static int RandomIndexUpTo(int max)
    {
        return max == 0 ? 0 : GameRandom.Next(max + 1);
    }

    public static int RandomIndex(int n)
    {
        return GameRandom.Next(n);
    }

    public static uint RandomRange(int min, int max)
    {
        int count = max - min + 1;
        return (uint)(min + (count >= 0 ? GameRandom.Next(count) : -GameRandom.Next(-count)));
    }

    public static int RandomElementIndex<T>(List<T> list)
    {
        return list.Count == 0 ? -1 : RandomIndexUpTo(list.Count - 1);
    }

    public static bool FindNamedValue(ImmutableArray<NamedValue> table, uint count, string? name, ref int value)
    {
        for (uint i = 0; i < count; i++)
        {
            if (table[(int)i].name != null && string.Equals(name, table[(int)i].name, StringComparison.OrdinalIgnoreCase))
            {
                value = table[(int)i].value;
                return true;
            }
        }
        return false;
    }

    public static void FindNamedValue(ImmutableArray<NamedValue> table, uint count, string? name, ref uint value)
    {
        for (uint i = 0; i < count; i++)
        {
            if (table[(int)i].name != null && string.Equals(name, table[(int)i].name, StringComparison.OrdinalIgnoreCase))
            {
                value = (uint)table[(int)i].value;
                return;
            }
        }
    }
}

public static partial class ContentBase_h
{
    public const int MISSION_EVENT_STATE = 1;
    public const int MISSION_EVENT_END = 3;
}

public sealed partial class ContentModule
{
    internal uint g_next_timer_id = 6;
}
