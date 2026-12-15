using System.Collections.Generic;

namespace Liberty.Game.Content;

public sealed class LabelObjects
{
    private readonly Dictionary<uint, LinkedList<ObjectId>> _labels = new();

    public void Add(uint label, ObjectId @object)
    {
        if (!_labels.TryGetValue(label, out LinkedList<ObjectId>? objects))
        {
            objects = new LinkedList<ObjectId>();
            _labels.Add(label, objects);
        }
        objects.AddLast(@object);
    }

    public LinkedListNode<ObjectId>? First(uint label)
    {
        return _labels.TryGetValue(label, out LinkedList<ObjectId>? objects) ? objects.First : null;
    }

    public int Count(uint label)
    {
        return _labels.TryGetValue(label, out LinkedList<ObjectId>? objects) ? objects.Count : 0;
    }

    public void Remove(ObjectId @object)
    {
        foreach (LinkedList<ObjectId> objects in _labels.Values)
        {
            LinkedListNode<ObjectId>? node = objects.First;
            while (node != null)
            {
                LinkedListNode<ObjectId>? next = node.Next;
                if (node.Value == @object)
                {
                    objects.Remove(node);
                }
                node = next;
            }
        }
    }
}
