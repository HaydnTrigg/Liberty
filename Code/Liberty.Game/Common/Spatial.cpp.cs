
namespace Liberty.Game.Common;
using static Liberty.Game.Common.Spatial_cpp;

public partial class ISpatialPartition
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();
}

public static partial class Globals
{
    public static ISpatialPartition? NewSpatial(string? type)
    {
        if (CRuntime.StrICmp(type, "BSP") == 0)
        {
            return new BspPartition();
        }
        if (CRuntime.StrICmp(type, "Linear") == 0)
        {
            return new LinearPartition();
        }
        return null;
    }

    public static void FreeSpatial(ISpatialPartition? partition)
    {
        partition?.Delete();
    }
}

internal static partial class Spatial_cpp
{
    public partial class Plane : Geometry.Plane, IClone<Plane>
    {
        public int classify_entry(Geometry.Sphere sphere)
        {
            return classify(sphere.center, sphere.radius);
        }

        public Plane Clone()
        {
            Plane copy = new Plane();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Plane other)
        {
            normal = other.normal;
            offset = other.offset;
        }
    }

    public partial class SplitTest : IClone<SplitTest>
    {
        public bool valid()
        {
            uint total = counts[0] + counts[1] + counts[2];
            return counts[0] < total && counts[1] < total && counts[2] < total;
        }

        public uint score()
        {
            if (!valid())
            {
                return 9999;
            }
            return (uint)global::System.Math.Abs((int)(counts[2] - counts[1])) + 2 * counts[0];
        }

        public void count(Plane p, global::System.ReadOnlySpan<ISpatialPartition.Entry> entries, int n)
        {
            plane.CopyFrom(p);
            counts[0] = counts[1] = counts[2] = 0;
            for (int i = 0; i < n; i++)
            {
                ++counts[plane.classify_entry(entries[i].sphere)];
            }
        }

        public void count(Plane p, StdVector<ISpatialPartition.Entry> entries)
        {
            count(p, entries.data(), entries.size());
        }

        public uint[] counts = new uint[3];
        public Plane plane = new();

        public SplitTest Clone()
        {
            SplitTest copy = new SplitTest();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(SplitTest other)
        {
            counts[0] = other.counts[0];
            counts[1] = other.counts[1];
            counts[2] = other.counts[2];
            plane.CopyFrom(other.plane);
        }
    }

    public partial class BspNode : IClone<BspNode>
    {
        public BspNode()
        {
            plane.normal = new Vector(0.0f, 0.0f, 0.0f);
            plane.offset = 0.0f;
            foreach (ISpatialPartition.Entry entry in entries)
            {
                entry.Zero();
            }
        }

        public bool is_split()
        {
            return global::System.Math.Abs(1.0 - plane.normal.MagnitudeSquared()) < 0.05;
        }

        public bool full()
        {
            return entries[7].@object != null;
        }

        public uint count()
        {
            uint i = 0;
            while (i < 8 && entries[i].@object != null)
            {
                i++;
            }
            return i;
        }

        public int index_of(object? @object)
        {
            uint n = count();
            for (uint i = 0; i < n; i++)
            {
                if (entries[i].@object == @object)
                {
                    return (int)i;
                }
            }
            return -1;
        }

        public void add(ISpatialPartition.Entry entry)
        {
            foreach (ISpatialPartition.Entry slot in entries)
            {
                if (slot.@object == null)
                {
                    slot.CopyFrom(entry);
                    return;
                }
            }
        }

        public void remove(object? @object)
        {
            uint n = count();
            for (uint i = 0; i < n; i++)
            {
                if (entries[i].@object == @object)
                {
                    entries[i].CopyFrom(entries[--n]);
                    entries[n].@object = null;
                    break;
                }
            }
        }

        public BspNode? find(object? @object)
        {
            if (index_of(@object) != -1)
            {
                return this;
            }
            foreach (BspNode? node in child)
            {
                if (node != null)
                {
                    BspNode? found = node.find(@object);
                    if (found != null)
                    {
                        return found;
                    }
                }
            }
            return null;
        }

        public Plane plane = new();
        public BspNode?[] child = new BspNode?[3];
        public ISpatialPartition.Entry[] entries = Arrays.New<ISpatialPartition.Entry>(8);

        public BspNode Clone()
        {
            BspNode copy = new BspNode();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(BspNode other)
        {
            plane.CopyFrom(other.plane);
            for (int i = 0; i < 3; i++)
            {
                child[i] = other.child[i];
            }
            for (int i = 0; i < 8; i++)
            {
                entries[i].CopyFrom(other.entries[i]);
            }
        }
    }

    internal static StdList<BspNode> bsp_nodes = new(() => new BspNode());

    internal static BspNode? new_node()
    {
        return bsp_nodes.emplace_back();
    }

    internal static void release_node(BspNode? node)
    {
        for (StdList<BspNode>.Iterator it = bsp_nodes.begin(); it != bsp_nodes.end(); ++it)
        {
            if (node == it.Value)
            {
                bsp_nodes.erase(it);
                break;
            }
        }
    }

    internal static Geometry.Sphere bounding_sphere(Geometry.Frustum frustum)
    {
        float range = frustum.farDistance;
        float angle = global::System.Math.Max(frustum.horizontalFov, frustum.verticalFov);
        float half = (float)(global::System.Math.Tan(angle * 0.5) * frustum.farDistance);
        Geometry.Sphere sphere = new Geometry.Sphere();
        float distance;

        if (range >= half)
        {
            distance = sphere.radius = (half * half + range * range) / (range + range);
        }
        else
        {
            sphere.radius = half;
            distance = frustum.farDistance;
        }

        sphere.center = frustum.transform.Translation - frustum.transform.Orientation.GetK() * distance;
        return sphere;
    }

    public partial class LinearPartition : ISpatialPartition
    {
        protected override void Destruct()
        {
            clear();
            base.Destruct();
        }

        public override void clear()
        {
            entries.resize(0);
        }

        public override void remove(object? @object)
        {
            entries.erase(Std.remove_if(entries.begin(), entries.end(),
                (ISpatialPartition.Entry entry) => entry.@object == @object), entries.end());
        }

        public override void add(ISpatialPartition.Entry entry)
        {
            entries.push_back(entry.Clone());
        }

        public override void build(global::System.ReadOnlySpan<ISpatialPartition.Entry> list, uint size)
        {
            for (uint i = 0; i < size; i++)
            {
                add(list[(int)i]);
            }
        }

        public override uint query(Geometry.Sphere sphere, ISpatialPartition.Result_2048 result)
        {
            foreach (ISpatialPartition.Entry entry in entries)
            {
                Vector offset = entry.sphere.center - sphere.center;
                float r = entry.sphere.radius + sphere.radius;
                if (offset.MagnitudeSquared() < r * r)
                {
                    result.add(entry.@object);
                }
            }
            return result.count;
        }

        public override void query(Geometry.Frustum frustum, ISpatialPartition.Result_2048 result)
        {
        }

        public StdVector<ISpatialPartition.Entry> entries = new(() => new ISpatialPartition.Entry());
    }

    public partial class BspPartition : ISpatialPartition
    {
        public BspPartition()
        {
            root = null;
        }

        protected override void Destruct()
        {
            clear();
            base.Destruct();
        }

        public override void clear()
        {
            if (root != null)
            {
                free_node(root);
                root = null;
            }
        }

        public void free_node(BspNode? node)
        {
            if (node != null)
            {
                if (node.is_split())
                {
                    foreach (BspNode? child in node.child)
                    {
                        free_node(child);
                    }
                }
                release_node(node);
            }
        }

        public override void remove(object? @object)
        {
            if (root == null)
            {
                return;
            }
            BspNode? node = root.find(@object);
            if (node != null)
            {
                node.remove(@object);
            }
        }

        public override void add(ISpatialPartition.Entry entry)
        {
            if (root == null)
            {
                root = new_node();
                root!.plane.set(new Vector(0.0f, 0.0f, 0.0f), new Vector(1.0f, 0.0f, 0.0f));
            }
            insert(root, entry);
        }

        public void add_below(BspNode? node, ISpatialPartition.Entry entry)
        {
            uint side = (uint)node!.plane.classify_entry(entry.sphere);
            if (node.child[side] != null)
            {
                insert(node.child[side], entry);
            }
            else
            {
                BspNode? child = new_node();
                node.child[side] = child;
                child!.add(entry);
            }
        }

        public void insert(BspNode? node, ISpatialPartition.Entry entry)
        {
            if (node!.is_split())
            {
                add_below(node, entry);
                return;
            }

            if (!node.full())
            {
                node.add(entry);
                return;
            }

            node.plane.choose(node.entries, 8);
            foreach (ISpatialPartition.Entry old_entry in node.entries)
            {
                add_below(node, old_entry);
                old_entry.@object = null;
            }
            add_below(node, entry);
        }

        public override void build(global::System.ReadOnlySpan<ISpatialPartition.Entry> list, uint size)
        {
            StdVector<ISpatialPartition.Entry> entries = new(() => new ISpatialPartition.Entry());
            for (int i = 0; i < size; i++)
            {
                entries.push_back(list[i].Clone());
            }
            if (root == null)
            {
                root = new_node();
                build_node(root, entries);
            }
        }

        public Plane split(StdVector<ISpatialPartition.Entry> entries, StdVector<ISpatialPartition.Entry> on, StdVector<ISpatialPartition.Entry> front, StdVector<ISpatialPartition.Entry> back)
        {
            int n = entries.size();
            Vector sum = new Vector(0.0f, 0.0f, 0.0f);
            foreach (ISpatialPartition.Entry entry in entries)
            {
                sum += entry.sphere.center;
            }
            Vector center = sum / (float)n;

            int best = 9999;
            Plane plane = new Plane();
            foreach (ISpatialPartition.Entry entry in entries)
            {
                Vector dir = entry.sphere.center - center;
                if (dir.MagnitudeSquared() < 0.05)
                {
                    continue;
                }

                Plane p = new Plane();
                p.set(center, dir);
                SplitTest test = new SplitTest();
                test.count(p, entries);
                int score = (int)test.score();
                if (score < best)
                {
                    best = score;
                    plane.CopyFrom(p);
                    if (score == 0)
                    {
                        break;
                    }
                }
            }

            foreach (ISpatialPartition.Entry entry in entries)
            {
                switch (plane.classify_entry(entry.sphere))
                {
                    case 1:
                        front.push_back(entry.Clone());
                        break;
                    case 2:
                        back.push_back(entry.Clone());
                        break;
                    default:
                        on.push_back(entry.Clone());
                        break;
                }
            }
            return plane;
        }

        public void build_node(BspNode? node, StdVector<ISpatialPartition.Entry> entries)
        {
            if (entries.size() <= 8)
            {
                foreach (ISpatialPartition.Entry entry in entries)
                {
                    node!.add(entry);
                }
                return;
            }

            StdVector<ISpatialPartition.Entry> on = new(() => new ISpatialPartition.Entry());
            StdVector<ISpatialPartition.Entry> front = new(() => new ISpatialPartition.Entry());
            StdVector<ISpatialPartition.Entry> back = new(() => new ISpatialPartition.Entry());
            node!.plane.CopyFrom(split(entries, on, front, back));
            foreach (ISpatialPartition.Entry entry in on)
            {
                add_below(node, entry);
            }
            if (!front.empty())
            {
                node.child[1] = new_node();
                build_node(node.child[1], front);
            }
            if (!back.empty())
            {
                node.child[2] = new_node();
                build_node(node.child[2], back);
            }
        }

        public override void query(Geometry.Frustum frustum, ISpatialPartition.Result_2048 result)
        {
            query(bounding_sphere(frustum), result);
        }

        public override uint query(Geometry.Sphere sphere, ISpatialPartition.Result_2048 result)
        {
            query(root, sphere, result);
            return result.size();
        }

        public void query(BspNode? node, Geometry.Sphere sphere, ISpatialPartition.Result_2048 result)
        {
            if (node == null)
            {
                return;
            }

            while (node.is_split())
            {
                int side = node.plane.classify(sphere.center, sphere.radius);
                if (side == 0)
                {
                    query(node.child[1], sphere, result);
                    query(node.child[2], sphere, result);
                }
                else
                {
                    query(node.child[side], sphere, result);
                }

                node = node.child[0];
                if (node == null)
                {
                    return;
                }
            }

            foreach (ISpatialPartition.Entry entry in node.entries)
            {
                if (entry.@object == null)
                {
                    break;
                }

                Vector offset = entry.sphere.center - sphere.center;
                float r = entry.sphere.radius + sphere.radius;
                if (offset.MagnitudeSquared() < r * r)
                {
                    result.add(entry.@object);
                }
            }
        }

        public BspNode? root;
    }

    public partial class Plane
    {
        public bool between(Geometry.Sphere a, Geometry.Sphere b)
        {
            Vector dir = b.center - a.center;
            if (dir.MagnitudeSquared() > 0.001)
            {
                set(a.center + normal * (a.radius + 0.1f), dir);
                return true;
            }
            return false;
        }

        public void fit(global::System.ReadOnlySpan<ISpatialPartition.Entry> entries, int count)
        {
            Vector center = new Vector(0.0f, 0.0f, 0.0f);
            for (int i = 0; i < count; i++)
            {
                center += entries[i].sphere.center;
            }
            center *= 1.0f / count;

            Vector dir;
            if (count == 2)
            {
                dir = entries[0].sphere.center - center;
                dir.Normalize();
            }
            else
            {
                dir = new Vector(0.0f, 0.0f, 0.0f);
                for (int i = 0; i < count; i++)
                {
                    Vector offset = entries[i].sphere.center - center;
                    float length = offset.Magnitude();
                    if (length > 0.01)
                    {
                        dir += offset * (1.0f / length);
                    }
                }

                float length2 = dir.Magnitude();
                if (length2 > 0.25)
                {
                    dir *= 1.0f / length2;
                }
                else
                {
                    dir = entries[0].sphere.center - center;
                    dir.Normalize();
                }
            }
            set(center, dir);
        }

        public void choose(global::System.ReadOnlySpan<ISpatialPartition.Entry> entries, int count)
        {
            fit(entries, count);

            SplitTest best = new SplitTest();
            best.count(this, entries, count);
            uint best_score = best.score();
            if (best_score == 0)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    if (between(entries[i].sphere, entries[j].sphere))
                    {
                        SplitTest test = new SplitTest();
                        test.count(this, entries, count);
                        uint score = test.score();
                        if (score < best_score)
                        {
                            best.CopyFrom(test);
                            best_score = score;
                            if (score == 0)
                            {
                                break;
                            }
                        }
                    }
                }
            }

            CopyFrom(best.plane);
        }
    }
}
