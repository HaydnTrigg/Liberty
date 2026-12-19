using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;

namespace Liberty.Game.Server.Space;

public class ObjectList : IReadOnlyList<ServerObject>
{
    private readonly List<ServerObject> _objects = [];

    private readonly Dictionary<ObjectId, ServerObject> _byId = [];

    public int Count => _objects.Count;

    public ServerObject this[int index] => _objects[index];

    public List<ServerObject>.Enumerator GetEnumerator() => _objects.GetEnumerator();

    IEnumerator<ServerObject> IEnumerable<ServerObject>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public ServerObject? Find(ObjectId id)
    {
        return _byId.GetValueOrDefault(id);
    }

    public ServerObject? Find(Predicate<ServerObject> match)
    {
        return _objects.Find(match);
    }

    public void Update(float delta, List<ServerObject> dead)
    {
        for (int index = 0; index < Count;)
        {
            ServerObject @object = this[index];
            if (!@object.Update(delta))
            {
                Remove(@object);
                dead.Add(@object);
            }
            if (index < Count && this[index] == @object)
            {
                index++;
            }
        }
    }

    public uint Find(Span<ObjectId> ids, uint maxIds, in Vector position, float radius, ObjectTypeSet types)
    {
        float radiusSquared = radius * radius;
        uint count = 0;
        for (int index = 0; count < maxIds && index < Count; index++)
        {
            ServerObject @object = this[index];
            SimpleObject? simple = @object.GetCommonObject() as SimpleObject;
            if (simple == null || !types.Contains(simple.GetObjectType()))
            {
                continue;
            }

            if (types.Overlaps(ObjectTypeSet.Ships) && @object.IsDead())
            {
                continue;
            }

            if (radius < 0.0 || (position - simple.GetPosition()).MagnitudeSquared() <= radiusSquared)
            {
                ids[(int)count++] = simple.GetId();
            }
        }
        return count;
    }

    public uint CountOfType(ObjectTypeSet types)
    {
        uint matching = 0;
        foreach (ServerObject @object in this)
        {
            if (types.Contains(@object.GetObjectType()))
            {
                matching++;
            }
        }
        return matching;
    }

    public void AddObject(ServerObject @object)
    {
        Debug.Assert(@object.Link.CommonObject != null, "adding a null cobject to ObjectList");

        ObjectId id = @object.GetId();
        if (id != ObjectId.None)
        {
            if (id.IsStatic)
            {
                ServerModule.Current._globalSolarMap[id] = @object;
            }
            else
            {
                ServerModule.Current._globalNonSolarMap[id] = @object;
            }
            _byId.TryAdd(id, @object);
        }
        _objects.Add(@object);
        @object.List = this;
    }

    public bool Remove(ServerObject @object)
    {
        if (!_objects.Remove(@object))
        {
            return false;
        }
        @object.List = null;
        if (_byId.TryGetValue(@object.GetId(), out ServerObject? found) && found == @object)
        {
            _byId.Remove(@object.GetId());
        }
        return true;
    }

    public void DeleteAll()
    {
        foreach (ServerObject @object in _objects)
        {
            @object.List = null;
        }
        _byId.Clear();
        StarSystem.DeleteObjects(_objects);
    }
}
