using System.Collections.Generic;

namespace Liberty.Game.Content;

public sealed class LabelObjects
{
    private readonly Dictionary<uint, LinkedList<uint>> _labels = new();

    public void Add(uint label, uint @object)
    {
        if (!_labels.TryGetValue(label, out LinkedList<uint>? objects))
        {
            objects = new LinkedList<uint>();
            _labels.Add(label, objects);
        }
        objects.AddLast(@object);
    }

    public LinkedListNode<uint>? First(uint label)
    {
        return _labels.TryGetValue(label, out LinkedList<uint>? objects) ? objects.First : null;
    }

    public int Count(uint label)
    {
        return _labels.TryGetValue(label, out LinkedList<uint>? objects) ? objects.Count : 0;
    }

    public void Remove(uint @object)
    {
        foreach (LinkedList<uint> objects in _labels.Values)
        {
            LinkedListNode<uint>? node = objects.First;
            while (node != null)
            {
                LinkedListNode<uint>? next = node.Next;
                if (node.Value == @object)
                {
                    objects.Remove(node);
                }
                node = next;
            }
        }
    }
}
