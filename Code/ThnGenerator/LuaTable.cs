using System;
using System.Collections.Generic;

namespace Liberty.ThnGenerator;

internal sealed class LuaTable
{
    private static readonly int[] s_dimensions =
        [5, 11, 23, 47, 97, 197, 397, 797, 1597, 3203, 6421, 12853, 25717, 51437, 102811, 205619, 411233, 822433,
        1644817, 3289613, 6579211, 13158023];

    private Node?[] _nodes;
    private int _used;

    public LuaTable(int sizeHint)
    {
        _nodes = new Node?[Redimension(sizeHint * 3 / 2)];
    }

    public IEnumerable<(object Key, object Value)> Entries
    {
        get
        {
            foreach (Node? node in _nodes)
            {
                if (node?.Value != null)
                {
                    yield return (node.Key, node.Value);
                }
            }
        }
    }

    public void Set(object key, object? value)
    {
        int index = Find(key);
        Node? node = _nodes[index];
        if (node == null)
        {
            if ((long)_used * 3 > (long)_nodes.Length * 2)
            {
                Rehash();
                index = Find(key);
            }
            _used++;
            node = _nodes[index] = new Node(key);
        }
        node.Value = value;
    }

    private static int Redimension(int size)
    {
        foreach (int dimension in s_dimensions)
        {
            if (dimension > size)
            {
                return dimension;
            }
        }
        throw new InvalidOperationException("table too large");
    }

    private static int Hash(object key)
    {
        int hash = key switch
        {
            double number => (int)number,
            string text => StandInHash(text),
            _ => throw new InvalidOperationException("a key that is neither a number nor a string"),
        };
        return hash >= 0 ? hash : -(hash + 1);
    }

    private static int StandInHash(string text)
    {
        uint hash = 2166136261;
        foreach (char character in text)
        {
            hash = (hash ^ character) * 16777619;
        }
        return (int)(hash & 0x7FFFFFFF);
    }

    private int Find(object key)
    {
        int size = _nodes.Length;
        int hash = Hash(key);
        int index = hash % size;
        while (_nodes[index] is Node node && !node.Key.Equals(key))
        {
            index += (hash & (size - 2)) + 1;
            if (index >= size)
            {
                index -= size;
            }
        }
        return index;
    }

    private void Rehash()
    {
        Node?[] old = _nodes;
        int realUse = 0;
        foreach (Node? node in old)
        {
            if (node?.Value != null)
            {
                realUse++;
            }
        }
        _nodes = new Node?[Redimension((realUse + 1) * 2)];
        _used = 0;
        foreach (Node? node in old)
        {
            if (node?.Value != null)
            {
                _nodes[Find(node.Key)] = node;
                _used++;
            }
        }
    }

    private sealed class Node(object key)
    {
        public object Key { get; } = key;

        public object? Value { get; set; }
    }
}
