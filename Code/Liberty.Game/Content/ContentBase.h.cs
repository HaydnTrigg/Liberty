global using static Liberty.Game.Content.ContentBase_h;

namespace Liberty.Game.Content;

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
    public string file { get; set => field = Text.Fit(value, 63); } = "";
}

public partial interface RefCounted : IRefCounted
{
    RefCounted_State RefCounted_state { get; }

    ref int refCount => ref RefCounted_state.refCount;

    void Delete() => RefCounted_state.Delete();

    int IRefCounted.AddRef()
    {
        return ++refCount;
    }

    int IRefCounted.Release()
    {
        int count = --refCount;
        if (count == 0)
        {
            Delete();
        }
        return count;
    }
}

public partial class RefCounted_State
{
    public RefCounted_State()
    {
        refCount = 1;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public int refCount;
}

public partial class RefPtr<T> where T : class, RefCounted
{
    public RefPtr()
    {
        @object = null;
    }

    public RefPtr(T? p)
    {
        @object = p;
        if (@object != null)
        {
            @object.AddRef();
        }
    }

    protected virtual void Destruct()
    {
        release();
    }

    public void Delete() => Destruct();

    public void release()
    {
        if (@object != null)
        {
            @object.Release();
            @object = null;
        }
    }

    public T? Arrow()
    {
        return @object;
    }

    public RefPtr<T> CopyFrom<U>(RefPtr<U> other) where U : class, T
    {
        if (@object != other.@object)
        {
            release();
            @object = other.@object;
            @object!.AddRef();
        }
        return this;
    }

    public RefPtr<T> CopyFrom(RefPtr<T> other)
    {
        release();
        @object = other.@object;
        if (@object != null)
        {
            @object.AddRef();
        }
        return this;
    }

    public RefPtr<T> CopyFrom(T? other)
    {
        if (@object != other)
        {
            release();
            @object = other;
            if (@object != null)
            {
                @object.AddRef();
            }
        }
        return this;
    }

    public T? @object;
}

public partial class RefList : IClone<RefList>
{
    public RefList()
    {
    }

    protected virtual void Destruct()
    {
        release_all();
    }

    public void Delete() => Destruct();

    public void release_all()
    {
        for (StdList<RefCounted?>.Iterator it = begin(); it != end(); ++it)
        {
            it.Value!.Release();
        }
        items.clear();
    }

    public StdList<RefCounted?>.Iterator begin()
    {
        return items.begin();
    }

    public StdList<RefCounted?>.Iterator end()
    {
        return items.end();
    }

    public void add(RefCounted? item)
    {
        items.push_back(item);
        item!.AddRef();
    }

    public StdList<RefCounted?> items = new();

    public RefList Clone()
    {
        RefList copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(RefList other)
    {
        release_all();
        items.CopyFrom(other.items);
        for (StdList<RefCounted?>.Iterator it = begin(); it != end(); ++it)
        {
            it.Value!.AddRef();
        }
    }
}

public partial class VectorSet<T> : StdVector<T>
{
    private static bool Same(T a, T b) => a is IEqual<T> record ? record.Equal(b) : StdEqual<T>.Default.Equals(a, b);

    public Iterator find(T value)
    {
        for (Iterator it = this.begin(); it != this.end(); ++it)
        {
            if (Same(it.Value, value))
            {
                return it;
            }
        }
        return this.end();
    }

    public bool contains(T value)
    {
        return find(value) != this.end();
    }

    public StdPair<Iterator, bool> insert(T value)
    {
        Iterator it = find(value);
        if (it != this.end())
        {
            return new StdPair<Iterator, bool>(it, false);
        }
        this.push_back(value);
        return new StdPair<Iterator, bool>(this.end() - 1, true);
    }

    public void insert(Iterator first, Iterator last)
    {
        for (; first != last; ++first)
        {
            insert(first.Value);
        }
    }

    public int remove(T value)
    {
        Iterator it = find(value);
        if (it == this.end())
        {
            return 0;
        }
        this.erase(it);
        return 1;
    }
}

public interface IEqual<T>
{
    bool Equal(T other);
}

public partial class weighted_list<T> : StdList<StdPair<T, float>>
{
    public StdList<StdPair<T, float>>.Iterator Pick()
    {
        float sum = 0.0f;
        for (StdList<StdPair<T, float>>.Iterator it = this.begin(); it != this.end(); ++it)
        {
            sum += it.Value.second;
        }
        if (sum == 0.0f)
        {
            return this.end();
        }

        float pick = CRuntime.rand() * (1.0f / 32768.0f) * sum;
        sum = 0.0f;
        for (StdList<StdPair<T, float>>.Iterator it = this.begin(); it != this.end(); ++it)
        {
            sum += it.Value.second;
            if (pick <= sum)
            {
                return it;
            }
        }
        return this.end();
    }
}

public partial class CountedKey<K> : IEqual<CountedKey<K>>
{
    public CountedKey(K key)
    {
        this.key = key;
        count = 1;
    }

    public bool Equal(CountedKey<K> other)
    {
        return StdEqual<K>.Default.Equals(key, other.key);
    }

    public K key;
    public int count;
}

public partial class CountedSet<K> : VectorSet<CountedKey<K>>
{
    public StdPair<Iterator, int> add(K key)
    {
        Iterator it = this.find(new CountedKey<K>(key));
        if (it != this.end())
        {
            int count = ++it.Value.count;
            return new StdPair<Iterator, int>(it, count);
        }
        it = this.insert(new CountedKey<K>(key)).first;
        return new StdPair<Iterator, int>(it, it.Value.count);
    }

    public void use(K key)
    {
        add(key);
    }

    public new void remove(CountedKey<K> value)
    {
        Iterator it = this.find(value);
        if (it != this.end() && --it.Value.count == 0)
        {
            this.erase(it);
        }
    }

    public bool release(K key, ref int left)
    {
        Iterator it = this.find(new CountedKey<K>(key));
        if (it == this.end())
        {
            if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref left))
            {
                left = 0;
            }
            return false;
        }

        it.Value.count--;
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref left))
        {
            left = it.Value.count;
        }
        if (it.Value.count == 0)
        {
            this.erase(it);
        }
        return true;
    }
}

public partial class NamedValue
{
    public string? name;
    public int value;
}

public partial class Singleton<T>
{
    public Singleton()
    {
        ms_Singleton = (T)(object)this;
    }

    protected virtual void Destruct()
    {
        ms_Singleton = default;
    }

    public void Delete() => Destruct();

    public static T? ms_Singleton;
}

public partial class GuideWaypoint : IClone<GuideWaypoint>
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

    public static readonly uint SHIPCLASS_ANY = CreateID("any");
    public static readonly uint SHIPCLASS_HOUSE_FIGHTERS = CreateID("house_fighters");
    public static readonly uint SHIPCLASS_FIGHTERS = CreateID("fighters");
    public static readonly uint SHIPCLASS_FREIGHTERS = CreateID("freighters");
    public static readonly uint SHIPCLASS_SMALL_SHIPS = CreateID("small_ships");
    public static readonly uint SHIPCLASS_CAPITALS = CreateID("capitals");
    public static readonly uint SHIPCLASS_TRANSPORTS = CreateID("transports");
    public static readonly uint SHIPCLASS_MERCHANTS = CreateID("merchants");
    public static readonly uint SHIPCLASS_UTILITY_SHIPS = CreateID("utility_ships");
    public static readonly uint SHIPCLASS_LARGE_SHIPS = CreateID("large_ships");
    public static readonly uint SHIPCLASS_FIGHTER = CreateID("fighter");
    public static readonly uint SHIPCLASS_FREIGHTER = CreateID("freighter");
    public static readonly uint SHIPCLASS_CLASS_FIGHTER = CreateID("class_fighter");
    public static readonly uint SHIPCLASS_CAN_USE_BERTHS = CreateID("can_use_berths");
    public static readonly uint SHIPCLASS_CAN_USE_SMALL_MOORS = CreateID("can_use_small_moors");
    public static readonly uint SHIPCLASS_CAN_USE_MEDIUM_MOORS = CreateID("can_use_medium_moors");
    public static readonly uint SHIPCLASS_CAN_USE_LARGE_MOORS = CreateID("can_use_large_moors");

    public static uint g_next_timer_id = 1;

    public static uint NextTimerId()
    {
        return g_next_timer_id++;
    }

    public static VectorSet<uint> Intersection(VectorSet<uint> a, VectorSet<uint> b)
    {
        VectorSet<uint> result = new();
        for (VectorSet<uint>.Iterator it = a.begin(); it != a.end(); ++it)
        {
            if (b.contains(it.Value))
            {
                result.insert(it.Value);
            }
        }
        return result;
    }

    public static double RandomFraction()
    {
        return CRuntime.rand() * (1.0f / 32768.0f);
    }

    public static bool RandomChance(float chance)
    {
        return CRuntime.rand() * (1.0f / 32768.0f) < chance;
    }

    public static float RandomBetween(float lo, float hi)
    {
        return (hi - lo) * (CRuntime.rand() * (1.0f / 32768.0f)) + lo;
    }

    public static int RandomIndexUpTo(int max)
    {
        return max == 0 ? 0 : CRuntime.rand() * (max + 1) / 0x8000;
    }

    public static int RandomIndex(int n)
    {
        return n * CRuntime.rand() / (CRuntime.RAND_MAX + 1);
    }

    public static uint RandomRange(int min, int max)
    {
        return (uint)(min + (max - min + 1) * CRuntime.rand() / 0x8000);
    }

    public static StdList<NpcShipArch?>.Iterator RandomElement(ref StdList<NpcShipArch?> c)
    {
        return RandomElementOf(c);
    }

    public static StdList<StdPair<uint, float>>.Iterator RandomElement(ref StdList<StdPair<uint, float>> c)
    {
        return RandomElementOf(c);
    }

    public static StdList<int>.Iterator RandomElement(ref StdList<int> c)
    {
        return RandomElementOf(c);
    }

    public static StdVector<BribeRecord>.Iterator RandomElement(ref StdVector<BribeRecord> c)
    {
        return RandomElementOf(c);
    }

    public static StdVector<KillableSolar?>.Iterator RandomElement(ref StdVector<KillableSolar?> c)
    {
        return RandomElementOf(c);
    }

    public static StdVector<KnowRecord>.Iterator RandomElement(ref StdVector<KnowRecord> c)
    {
        return RandomElementOf(c);
    }

    public static StdVector<NpcMission>.Iterator RandomElement(ref StdVector<NpcMission> c)
    {
        return RandomElementOf(c);
    }

    public static StdVector<VignetteCriticalLoot?>.Iterator RandomElement(ref StdVector<VignetteCriticalLoot?> c)
    {
        return RandomElementOf(c);
    }

    public static StdVector<VignetteOfferText>.Iterator RandomElement(ref StdVector<VignetteOfferText> c)
    {
        return RandomElementOf(c);
    }

    public static StdVector<int>.Iterator RandomElement(ref StdVector<int> c)
    {
        return RandomElementOf(c);
    }

    public static StdVector<string>.Iterator RandomElement(ref StdVector<string> c)
    {
        return RandomElementOf(c);
    }

    public static StdVector<StdVector<string>.Iterator>.Iterator RandomElement(ref StdVector<StdVector<string>.Iterator> c)
    {
        return RandomElementOf(c);
    }

    public static StdVector<uint>.Iterator RandomElement(ref StdVector<uint> c)
    {
        return RandomElementOf(c);
    }

    public static TradeLaneRings.Iterator RandomElement(ref TradeLaneRings c)
    {
        return RandomElementOf(c);
    }

    public static VectorSet<TradeLaneRings>.Iterator RandomElement(ref VectorSet<TradeLaneRings> c)
    {
        return RandomElementOf(c);
    }

    public static VectorSet<uint>.Iterator RandomElement(ref VectorSet<uint> c)
    {
        return RandomElementOf(c);
    }

    private static StdVector<T>.Iterator RandomElementOf<T>(StdVector<T> c)
    {
        if (c.empty())
        {
            return c.end();
        }
        StdVector<T>.Iterator it = c.begin();
        Std.advance(ref it, RandomIndexUpTo(c.size() - 1));
        return it;
    }

    private static StdList<T>.Iterator RandomElementOf<T>(StdList<T> c)
    {
        if (c.empty())
        {
            return c.end();
        }
        StdList<T>.Iterator it = c.begin();
        Std.advance(ref it, RandomIndexUpTo(c.size() - 1));
        return it;
    }

    public static bool FindNamedValue(NamedValue[] table, uint count, string? name, ref int value)
    {
        for (uint i = 0; i < count; i++)
        {
            if (table[(int)i].name != null && CRuntime.StrICmp(name, table[(int)i].name) == 0)
            {
                value = table[(int)i].value;
                return true;
            }
        }
        return false;
    }

    public static bool FindNamedValue(NamedValue[] table, uint count, string? name, ref uint value)
    {
        for (uint i = 0; i < count; i++)
        {
            if (table[(int)i].name != null && CRuntime.StrICmp(name, table[(int)i].name) == 0)
            {
                value = (uint)table[(int)i].value;
                return true;
            }
        }
        return false;
    }
}

public static partial class ContentBase_h
{
    public const int MISSION_EVENT_STATE = 1;
    public const int MISSION_EVENT_END = 3;
}
