using System;

namespace Liberty.Client.Flight;

public class LightTree
{
    internal const int Capacity = 256;

    public class Entry
    {
        public LightTree.Entry? Next;
        public GameLight? Light;
        public int X;
        public int Z;
        public int Radius;

        public void CopyFrom(Entry other)
        {
            Next = other.Next;
            Light = other.Light;
            X = other.X;
            Z = other.Z;
            Radius = other.Radius;
        }
    }

    public class Node
    {
        public LightTree.Node?[] Children = new LightTree.Node?[4];
        public LightTree.Entry? Entries;
        public int X;
        public int Z;
        public int HalfSide;
    }

    public LightTree()
    {
        RootSideLength = 36000;
        Clear();
    }

    public void Clear()
    {
        Root.Children[0] = null;
        Root.Children[1] = null;
        Root.Children[2] = null;
        Root.Children[3] = null;
        Root.Entries = null;
        Root.X = 0;
        Root.Z = 0;
        Root.HalfSide = RootSideLength / 2;

        FreeEntries = null;
        for (int entryIndex = 0; entryIndex < Capacity; entryIndex++)
        {
            Entries[entryIndex].Next = FreeEntries;
            FreeEntries = Entries[entryIndex];
        }

        FreeNodes = null;
        for (int nodeIndex = 0; nodeIndex < Capacity; nodeIndex++)
        {
            Nodes[nodeIndex].Children[0] = FreeNodes;
            FreeNodes = Nodes[nodeIndex];
        }
    }

    public LightTree.Node? NewNode()
    {
        LightTree.Node? node = FreeNodes;
        if (node != null)
        {
            FreeNodes = node.Children[0];
            node.Children[0] = null;
            node.Children[1] = null;
            node.Children[2] = null;
            node.Children[3] = null;
            node.Entries = null;
        }
        return node;
    }

    public LightTree.Node? GetChild(LightTree.Node node, int index, int sideX, int sideZ)
    {
        LightTree.Node? child = node.Children[index];
        if (child == null)
        {
            child = NewNode();
            if (child == null)
            {
                return null;
            }
            node.Children[index] = child;
            child.HalfSide = node.HalfSide / 2;
            child.X = node.X + sideX * child.HalfSide;
            child.Z = node.Z + sideZ * child.HalfSide;
        }
        return child;
    }

    public void Insert(LightTree.Node node, LightTree.Entry entry)
    {
        if (node.HalfSide >= entry.Radius)
        {
            int radius = entry.Radius;
            int offsetX = entry.X - node.X;
            int offsetZ = entry.Z - node.Z;
            if (offsetX < radius)
            {
                if (offsetZ < radius)
                {
                    LightTree.Node? child = GetChild(node, 1, -1, -1);
                    if (child != null)
                    {
                        Insert(child, entry);
                    }
                }
                if (-offsetZ < radius)
                {
                    LightTree.Node? child = GetChild(node, 3, -1, 1);
                    if (child != null)
                    {
                        Insert(child, entry);
                    }
                }
            }
            if (-offsetX < radius)
            {
                if (offsetZ < radius)
                {
                    LightTree.Node? child = GetChild(node, 0, 1, -1);
                    if (child != null)
                    {
                        Insert(child, entry);
                    }
                }
                if (-offsetZ < radius)
                {
                    LightTree.Node? child = GetChild(node, 2, 1, 1);
                    if (child != null)
                    {
                        Insert(child, entry);
                    }
                }
            }
        }
        else
        {
            LightTree.Entry? slot = FreeEntries;
            if (slot != null)
            {
                FreeEntries = slot.Next;
                slot.CopyFrom(entry);
                slot.Next = node.Entries;
                node.Entries = slot;
            }
        }
    }

    public int Collect(global::System.Span<LightTree.Node> found, LightTree.Node? node, LightTree.Entry area)
    {
        if (node == null)
        {
            return 0;
        }

        int count = 0;
        if (node.Entries != null)
        {
            found[count++] = node;
        }

        int offsetX = area.X - node.X;
        int offsetZ = area.Z - node.Z;
        int radius = area.Radius;
        if (offsetX < radius)
        {
            if (offsetZ < radius)
            {
                count += Collect(found.Slice(count), node.Children[1], area);
            }
            if (-offsetZ < radius)
            {
                count += Collect(found.Slice(count), node.Children[3], area);
            }
        }
        if (-offsetX < radius)
        {
            if (offsetZ < radius)
            {
                count += Collect(found.Slice(count), node.Children[0], area);
            }
            if (-offsetZ < radius)
            {
                count += Collect(found.Slice(count), node.Children[2], area);
            }
        }
        return count;
    }

    public LightTree.Entry[] Entries = Arrays.New<LightTree.Entry>(Capacity);
    public LightTree.Entry? FreeEntries;
    public LightTree.Node[] Nodes = Arrays.New<LightTree.Node>(Capacity);
    public LightTree.Node? FreeNodes;
    public LightTree.Node Root = new();
    public int RootSideLength;
}
