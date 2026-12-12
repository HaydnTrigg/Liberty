using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Liberty.Game.Common;

public abstract class SpatialPartition
{
    public class Entry
    {
        public Entry()
        {
        }

        public Entry(object? entryObject, in Vector position, float radius)
        {
            Object = entryObject;
            Sphere = new Geometry.Sphere(position, radius);
        }

        public object? Object;
        public Geometry.Sphere Sphere = new();

        public Entry Clone()
        {
            Entry copy = new Entry();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Entry other)
        {
            Object = other.Object;
            Sphere.Center = other.Sphere.Center;
            Sphere.Radius = other.Sphere.Radius;
        }

        public void Zero()
        {
            Object = null;
            Sphere.Center = default;
            Sphere.Radius = 0.0f;
        }
    }

    public class QueryResult
    {
        public const int MaxCount = 2048;

        public QueryResult()
        {
            Count = 0;
            Capacity = MaxCount;
        }

        public object? this[uint index] { get => index < Count ? Objects[index] : null; }

        public void Add(object? @object)
        {
            if (@object != null && Count < Capacity)
            {
                if (Count == Objects.Length)
                {
                    global::System.Array.Resize(ref Objects, global::System.Math.Min(Objects.Length * 2, MaxCount));
                }
                Objects[Count++] = @object;
            }
        }

        public uint Size()
        {
            return Count;
        }

        public uint Capacity;
        public uint Count;
        public object?[] Objects = new object?[16];
    }

    public abstract void Clear();

    public abstract void Remove(object? @object);

    public abstract void Add(SpatialPartition.Entry entry);

    public void Add(object? @object, in Vector position, float radius)
    {
        Add(new Entry(@object, position, radius));
    }

    public abstract void Build(global::System.ReadOnlySpan<SpatialPartition.Entry> entries, uint count);

    public abstract uint Query(Geometry.Sphere sphere, SpatialPartition.QueryResult result);

    public abstract void Query(Geometry.Frustum frustum, SpatialPartition.QueryResult result);

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    internal class LinearPartition : SpatialPartition
    {
        protected override void Destruct()
        {
            Clear();
            base.Destruct();
        }

        public override void Clear()
        {
            Entries.Clear();
        }

        public override void Remove(object? @object)
        {
            Entries.RemoveAll(entry => entry.Object == @object);
        }

        public override void Add(SpatialPartition.Entry entry)
        {
            Entries.Add(entry.Clone());
        }

        public override void Build(global::System.ReadOnlySpan<SpatialPartition.Entry> list, uint size)
        {
            for (uint entryIndex = 0; entryIndex < size; entryIndex++)
            {
                Add(list[(int)entryIndex]);
            }
        }

        public override uint Query(Geometry.Sphere sphere, SpatialPartition.QueryResult result)
        {
            foreach (SpatialPartition.Entry entry in Entries)
            {
                Vector offset = entry.Sphere.Center - sphere.Center;
                float reach = entry.Sphere.Radius + sphere.Radius;
                if (offset.MagnitudeSquared() < reach * reach)
                {
                    result.Add(entry.Object);
                }
            }
            return result.Count;
        }

        public override void Query(Geometry.Frustum frustum, SpatialPartition.QueryResult result)
        {
        }

        public List<SpatialPartition.Entry> Entries = [];
    }

    internal class BspPartition : SpatialPartition
    {
        public BspPartition()
        {
            Root = null;
        }

        protected override void Destruct()
        {
            Clear();
            base.Destruct();
        }

        public override void Clear()
        {
            if (Root != null)
            {
                FreeNode(Root);
                Root = null;
            }
        }

        public void FreeNode(BspNode? node)
        {
            if (node != null)
            {
                if (node.IsSplit())
                {
                    foreach (BspNode? child in node.Children)
                    {
                        FreeNode(child);
                    }
                }
                ReleaseNode(node);
            }
        }

        public override void Remove(object? @object)
        {
            if (Root == null)
            {
                return;
            }
            BspNode? node = Root.Find(@object);
            if (node != null)
            {
                node.Remove(@object);
            }
        }

        public override void Add(SpatialPartition.Entry entry)
        {
            if (Root == null)
            {
                Root = NewNode();
                Root!.Plane.Set(new Vector(0.0f, 0.0f, 0.0f), new Vector(1.0f, 0.0f, 0.0f));
            }
            Insert(Root, entry);
        }

        public void AddBelow(BspNode? node, SpatialPartition.Entry entry)
        {
            uint side = (uint)node!.Plane.ClassifyEntry(entry.Sphere);
            if (node.Children[side] != null)
            {
                Insert(node.Children[side], entry);
            }
            else
            {
                BspNode? child = NewNode();
                node.Children[side] = child;
                child!.Add(entry);
            }
        }

        public void Insert(BspNode? node, SpatialPartition.Entry entry)
        {
            if (node!.IsSplit())
            {
                AddBelow(node, entry);
                return;
            }

            if (!node.Full())
            {
                node.Add(entry);
                return;
            }

            node.Plane.Choose(node.Entries, LeafCapacity);
            foreach (SpatialPartition.Entry oldEntry in node.Entries)
            {
                AddBelow(node, oldEntry);
                oldEntry.Object = null;
            }
            AddBelow(node, entry);
        }

        public override void Build(global::System.ReadOnlySpan<SpatialPartition.Entry> list, uint size)
        {
            List<SpatialPartition.Entry> entries = [];
            for (int entryIndex = 0; entryIndex < size; entryIndex++)
            {
                entries.Add(list[entryIndex].Clone());
            }
            if (Root == null)
            {
                Root = NewNode();
                BuildNode(Root, entries);
            }
        }

        public SplitPlane Split(List<SpatialPartition.Entry> entries, List<SpatialPartition.Entry> touching, List<SpatialPartition.Entry> front, List<SpatialPartition.Entry> back)
        {
            int count = entries.Count;
            Vector sum = new Vector(0.0f, 0.0f, 0.0f);
            foreach (SpatialPartition.Entry entry in entries)
            {
                sum += entry.Sphere.Center;
            }
            Vector center = sum / (float)count;

            int best = 9999;
            SplitPlane plane = new SplitPlane();
            foreach (SpatialPartition.Entry entry in entries)
            {
                Vector direction = entry.Sphere.Center - center;
                if (direction.MagnitudeSquared() < 0.05)
                {
                    continue;
                }

                SplitPlane candidate = new SplitPlane();
                candidate.Set(center, direction);
                SplitTest test = new SplitTest();
                test.Count(candidate, entries);
                int score = (int)test.Score();
                if (score < best)
                {
                    best = score;
                    plane.CopyFrom(candidate);
                    if (score == 0)
                    {
                        break;
                    }
                }
            }

            foreach (SpatialPartition.Entry entry in entries)
            {
                switch (plane.ClassifyEntry(entry.Sphere))
                {
                    case SplitPlane.Front:
                        front.Add(entry.Clone());
                        break;
                    case SplitPlane.Behind:
                        back.Add(entry.Clone());
                        break;
                    default:
                        touching.Add(entry.Clone());
                        break;
                }
            }
            return plane;
        }

        public void BuildNode(BspNode? node, List<SpatialPartition.Entry> entries)
        {
            if (entries.Count <= LeafCapacity)
            {
                foreach (SpatialPartition.Entry entry in entries)
                {
                    node!.Add(entry);
                }
                return;
            }

            List<SpatialPartition.Entry> touching = [];
            List<SpatialPartition.Entry> front = [];
            List<SpatialPartition.Entry> back = [];
            node!.Plane.CopyFrom(Split(entries, touching, front, back));
            foreach (SpatialPartition.Entry entry in touching)
            {
                AddBelow(node, entry);
            }
            if (front.Count != 0)
            {
                node.Children[SplitPlane.Front] = NewNode();
                BuildNode(node.Children[SplitPlane.Front], front);
            }
            if (back.Count != 0)
            {
                node.Children[SplitPlane.Behind] = NewNode();
                BuildNode(node.Children[SplitPlane.Behind], back);
            }
        }

        public override void Query(Geometry.Frustum frustum, SpatialPartition.QueryResult result)
        {
            Query(BoundingSphere(frustum), result);
        }

        public override uint Query(Geometry.Sphere sphere, SpatialPartition.QueryResult result)
        {
            Query(Root, sphere, result);
            return result.Size();
        }

        public void Query(BspNode? node, Geometry.Sphere sphere, SpatialPartition.QueryResult result)
        {
            if (node == null)
            {
                return;
            }

            while (node.IsSplit())
            {
                int side = node.Plane.Classify(sphere.Center, sphere.Radius);
                if (side == SplitPlane.Touching)
                {
                    Query(node.Children[SplitPlane.Front], sphere, result);
                    Query(node.Children[SplitPlane.Behind], sphere, result);
                }
                else
                {
                    Query(node.Children[side], sphere, result);
                }

                node = node.Children[SplitPlane.Touching];
                if (node == null)
                {
                    return;
                }
            }

            foreach (SpatialPartition.Entry entry in node.Entries)
            {
                if (entry.Object == null)
                {
                    break;
                }

                Vector offset = entry.Sphere.Center - sphere.Center;
                float reach = entry.Sphere.Radius + sphere.Radius;
                if (offset.MagnitudeSquared() < reach * reach)
                {
                    result.Add(entry.Object);
                }
            }
        }

        public BspNode? Root;

        internal const int LeafCapacity = 8;

        internal class SplitTest
        {
            public bool Valid()
            {
                uint total = Counts[0] + Counts[1] + Counts[2];
                return Counts[0] < total && Counts[1] < total && Counts[2] < total;
            }

            public uint Score()
            {
                if (!Valid())
                {
                    return 9999;
                }
                return (uint)global::System.Math.Abs((int)(Counts[SplitPlane.Behind] - Counts[SplitPlane.Front])) + 2 * Counts[SplitPlane.Touching];
            }

            public void Count(SplitPlane plane, global::System.ReadOnlySpan<SpatialPartition.Entry> entries, int count)
            {
                Plane.CopyFrom(plane);
                Counts[0] = Counts[1] = Counts[2] = 0;
                for (int entryIndex = 0; entryIndex < count; entryIndex++)
                {
                    ++Counts[Plane.ClassifyEntry(entries[entryIndex].Sphere)];
                }
            }

            public void Count(SplitPlane plane, List<SpatialPartition.Entry> entries)
            {
                Count(plane, CollectionsMarshal.AsSpan(entries), entries.Count);
            }

            public uint[] Counts = new uint[3];
            public SplitPlane Plane = new();

            public void CopyFrom(SplitTest other)
            {
                Counts[0] = other.Counts[0];
                Counts[1] = other.Counts[1];
                Counts[2] = other.Counts[2];
                Plane.CopyFrom(other.Plane);
            }
        }

        internal class BspNode
        {
            public BspNode()
            {
                Plane.Normal = new Vector(0.0f, 0.0f, 0.0f);
                Plane.Offset = 0.0f;
                foreach (SpatialPartition.Entry entry in Entries)
                {
                    entry.Zero();
                }
            }

            public bool IsSplit()
            {
                return global::System.Math.Abs(1.0 - Plane.Normal.MagnitudeSquared()) < 0.05;
            }

            public bool Full()
            {
                return Entries[LeafCapacity - 1].Object != null;
            }

            public uint Count()
            {
                uint count = 0;
                while (count < LeafCapacity && Entries[count].Object != null)
                {
                    count++;
                }
                return count;
            }

            public int IndexOf(object? @object)
            {
                uint count = Count();
                for (uint entryIndex = 0; entryIndex < count; entryIndex++)
                {
                    if (Entries[entryIndex].Object == @object)
                    {
                        return (int)entryIndex;
                    }
                }
                return -1;
            }

            public void Add(SpatialPartition.Entry entry)
            {
                foreach (SpatialPartition.Entry slot in Entries)
                {
                    if (slot.Object == null)
                    {
                        slot.CopyFrom(entry);
                        return;
                    }
                }
            }

            public void Remove(object? @object)
            {
                uint count = Count();
                for (uint entryIndex = 0; entryIndex < count; entryIndex++)
                {
                    if (Entries[entryIndex].Object == @object)
                    {
                        Entries[entryIndex].CopyFrom(Entries[--count]);
                        Entries[count].Object = null;
                        break;
                    }
                }
            }

            public BspNode? Find(object? @object)
            {
                if (IndexOf(@object) != -1)
                {
                    return this;
                }
                foreach (BspNode? node in Children)
                {
                    if (node != null)
                    {
                        BspNode? found = node.Find(@object);
                        if (found != null)
                        {
                            return found;
                        }
                    }
                }
                return null;
            }

            public SplitPlane Plane = new();
            public BspNode?[] Children = new BspNode?[3];
            public SpatialPartition.Entry[] Entries = Arrays.New<SpatialPartition.Entry>(LeafCapacity);
        }

        internal static List<SpatialPartition.BspPartition.BspNode> s_bspNodes = [];

        internal static SpatialPartition.BspPartition.BspNode? NewNode()
        {
            SpatialPartition.BspPartition.BspNode node = new();
            SpatialPartition.BspPartition.s_bspNodes.Add(node);
            return node;
        }

        internal static void ReleaseNode(SpatialPartition.BspPartition.BspNode? node)
        {
            SpatialPartition.BspPartition.s_bspNodes.Remove(node!);
        }

        internal static Geometry.Sphere BoundingSphere(Geometry.Frustum frustum)
        {
            float range = frustum.FarDistance;
            float angle = global::System.Math.Max(frustum.HorizontalFov, frustum.VerticalFov);
            float half = (float)(global::System.Math.Tan(angle * 0.5) * frustum.FarDistance);
            Geometry.Sphere sphere = new Geometry.Sphere();
            float distance;

            if (range >= half)
            {
                distance = sphere.Radius = (half * half + range * range) / (range + range);
            }
            else
            {
                sphere.Radius = half;
                distance = frustum.FarDistance;
            }

            sphere.Center = frustum.Transform.Translation - frustum.Transform.Orientation.GetK() * distance;
            return sphere;
        }
    }

    public static SpatialPartition? Create(string? type)
    {
        if (string.Equals(type, "BSP", StringComparison.OrdinalIgnoreCase))
        {
            return new SpatialPartition.BspPartition();
        }
        if (string.Equals(type, "Linear", StringComparison.OrdinalIgnoreCase))
        {
            return new SpatialPartition.LinearPartition();
        }
        return null;
    }

    public static void Free(SpatialPartition? partition)
    {
        partition?.Delete();
    }

    internal class SplitPlane : Geometry.Plane
    {
        internal const int Touching = 0;

        internal const int Front = 1;

        internal const int Behind = 2;

        public int ClassifyEntry(Geometry.Sphere sphere)
        {
            return Classify(sphere.Center, sphere.Radius);
        }

        public void CopyFrom(SplitPlane other)
        {
            Normal = other.Normal;
            Offset = other.Offset;
        }

        public bool Between(Geometry.Sphere nearSphere, Geometry.Sphere farSphere)
        {
            Vector direction = farSphere.Center - nearSphere.Center;
            if (direction.MagnitudeSquared() > 0.001)
            {
                Set(nearSphere.Center + Normal * (nearSphere.Radius + 0.1f), direction);
                return true;
            }
            return false;
        }

        public void Fit(global::System.ReadOnlySpan<SpatialPartition.Entry> entries, int count)
        {
            Vector center = new Vector(0.0f, 0.0f, 0.0f);
            for (int entryIndex = 0; entryIndex < count; entryIndex++)
            {
                center += entries[entryIndex].Sphere.Center;
            }
            center *= 1.0f / count;

            Vector direction;
            if (count == 2)
            {
                direction = entries[0].Sphere.Center - center;
                direction.Normalize();
            }
            else
            {
                direction = new Vector(0.0f, 0.0f, 0.0f);
                for (int entryIndex = 0; entryIndex < count; entryIndex++)
                {
                    Vector offset = entries[entryIndex].Sphere.Center - center;
                    float length = offset.Magnitude();
                    if (length > 0.01)
                    {
                        direction += offset * (1.0f / length);
                    }
                }

                float directionLength = direction.Magnitude();
                if (directionLength > 0.25)
                {
                    direction *= 1.0f / directionLength;
                }
                else
                {
                    direction = entries[0].Sphere.Center - center;
                    direction.Normalize();
                }
            }
            Set(center, direction);
        }

        public void Choose(global::System.ReadOnlySpan<SpatialPartition.Entry> entries, int count)
        {
            Fit(entries, count);

            SpatialPartition.BspPartition.SplitTest best = new SpatialPartition.BspPartition.SplitTest();
            best.Count(this, entries, count);
            uint bestScore = best.Score();
            if (bestScore == 0)
            {
                return;
            }

            for (int firstIndex = 0; firstIndex < count; firstIndex++)
            {
                for (int secondIndex = firstIndex + 1; secondIndex < count; secondIndex++)
                {
                    if (Between(entries[firstIndex].Sphere, entries[secondIndex].Sphere))
                    {
                        SpatialPartition.BspPartition.SplitTest test = new SpatialPartition.BspPartition.SplitTest();
                        test.Count(this, entries, count);
                        uint score = test.Score();
                        if (score < bestScore)
                        {
                            best.CopyFrom(test);
                            bestScore = score;
                            if (score == 0)
                            {
                                break;
                            }
                        }
                    }
                }
            }

            CopyFrom(best.Plane);
        }
    }
}
