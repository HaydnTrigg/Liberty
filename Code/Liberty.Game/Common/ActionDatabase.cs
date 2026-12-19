using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public class ActionDatabase
{
    private readonly List<ObjectAction> _actions = [];

    protected virtual void Destruct()
    {
        Free();
    }

    public void Delete() => Destruct();

    public void Add(ObjectAction? action)
    {
        if (action != null)
        {
            _actions.Add(action);
        }
    }

    public void Update(float delta)
    {
        for (int index = 0; index < _actions.Count;)
        {
            ObjectAction action = _actions[index];
            if (!action.Update(delta))
            {
                Remove(action);
            }
            if (index < _actions.Count && _actions[index] == action)
            {
                index++;
            }
        }
    }

    public void Remove(ObjectAction? action)
    {
        if (action != null)
        {
            _actions.Remove(action);
            action.Delete();
        }
    }

    public ObjectAction? Find(string? id)
    {
        return _actions.Find(action => string.Equals(id, action.GetId(), StringComparison.Ordinal));
    }

    public int GetActionCount()
    {
        return _actions.Count;
    }

    public void Free()
    {
        for (int index = 0; index < _actions.Count; index++)
        {
            _actions[index].Delete();
        }
        _actions.Clear();
    }
}
