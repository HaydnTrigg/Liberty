
namespace Liberty.Game.Common;

public abstract partial class ISpatialPartition
{
    public partial class Entry : IClone<Entry>
    {
        public Entry()
        {
        }

        public Entry(object? entry_object, in Vector position, float radius)
        {
            @object = entry_object;
            sphere = new Geometry.Sphere(position, radius);
        }

        public object? @object;
        public Geometry.Sphere sphere = new();

        public Entry Clone()
        {
            Entry copy = new Entry();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Entry other)
        {
            @object = other.@object;
            sphere.center = other.sphere.center;
            sphere.radius = other.sphere.radius;
        }

        public void Zero()
        {
            @object = null;
            sphere.center = default;
            sphere.radius = 0.0f;
        }
    }

    public partial class Ray
    {
        public Ray()
        {
        }

        public Vector origin;
        public Vector direction;
        public float length;
    }

    public partial class Stats
    {
        public uint unknown00;
        public uint unknown04;
        public uint unknown08;
        public uint unknown0C;
        public uint unknown10;
        public uint unknown14;

        public void Zero()
        {
            unknown00 = 0;
            unknown04 = 0;
            unknown08 = 0;
            unknown0C = 0;
            unknown10 = 0;
            unknown14 = 0;
        }
    }

    public partial class Result_2048
    {
        public const int N = 2048;

        public Result_2048()
        {
            count = 0;
            room = N;
        }

        public object? this[uint index] { get => index < count ? objects[index] : null; }

        public void add(object? @object)
        {
            if (@object != null && count < room)
            {
                if (count == objects.Length)
                {
                    global::System.Array.Resize(ref objects, global::System.Math.Min(objects.Length * 2, N));
                }
                objects[count++] = @object;
            }
        }

        public uint size()
        {
            return count;
        }

        public uint room;
        public uint count;
        public object?[] objects = new object?[16];
    }

    public abstract int unknown04();

    public abstract void clear();

    public abstract void remove(object? @object);

    public abstract void add(ISpatialPartition.Entry entry);

    public void add(object? @object, in Vector position, float radius)
    {
        add(new Entry(@object, position, radius));
    }

    public abstract void build(global::System.ReadOnlySpan<ISpatialPartition.Entry> entries, uint count);

    public abstract uint query(ISpatialPartition.Ray ray, ISpatialPartition.Result_2048 result);

    public abstract uint query(Geometry.Sphere sphere, ISpatialPartition.Result_2048 result);

    public abstract uint query(Geometry.Frustum frustum, ISpatialPartition.Result_2048 result);

    public abstract void get_stats(ISpatialPartition.Stats? stats);
}
