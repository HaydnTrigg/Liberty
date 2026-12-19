using System;
using System.Linq;
using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

public class HardpointSummary
{
    private int _count;
    private string?[] _names = [];
    private HardpointInfo[] _infos = [];
    private EngineInstance?[] _instances = [];
    public HardpointSummary()
    {
        Clear();
    }

    protected virtual void Destruct()
    {
        Destroy();
    }

    public void Delete() => Destruct();

    public void Clear()
    {
        _count = 0;
        _names = [];
        _infos = [];
        _instances = [];
    }

    public void Destroy()
    {
        for (int nameIndex = 0; nameIndex < _count; nameIndex++)
        {
            _names[nameIndex] = null;
        }
        _names = [];
        _infos = [];
        _instances = [];
        Clear();
    }

    public int GetCount()
    {
        return _count;
    }

    public string? GetName(int index)
    {
        return _names[index];
    }

    public HardpointInfo GetInfo(int index)
    {
        return _infos[index];
    }

    public EngineInstance? GetInstance(int index)
    {
        return _instances[index];
    }

    public int FindName(string? name)
    {
        int index = -1;
        for (int hardpointIndex = 0; hardpointIndex < _count; hardpointIndex++)
        {
            if (string.Equals(_names[hardpointIndex], name, StringComparison.OrdinalIgnoreCase))
            {
                index = hardpointIndex;
            }
        }
        return index;
    }

    public EngineInstance? FindNameInstance(string? name)
    {
        int index = FindName(name);
        if (index != -1)
        {
            return _instances[index];
        }
        return null;
    }

    public HardpointInfo? GetInfoByName(string? name)
    {
        HardpointInfo? hardpointInfo = null;
        for (int hardpointIndex = 0; hardpointIndex < _count; hardpointIndex++)
        {
            if (string.Equals(_names[hardpointIndex], name, StringComparison.OrdinalIgnoreCase))
            {
                hardpointInfo = _infos[hardpointIndex];
            }
        }
        return hardpointInfo;
    }

    private void CountHardpoints(EngineInstance instance)
    {
        _count = 0;
        foreach (EngineInstance part in CompoundInstances.SelfAndParts(instance))
        {
            _count += part.Archetype.HardpointNames.Count();
        }
    }

    private void FillHardpoints(EngineInstance instance)
    {
        int index = 0;
        foreach (EngineInstance part in CompoundInstances.SelfAndParts(instance))
        {
            EngineArchetype archetype = part.Archetype;
            foreach (string name in archetype.HardpointNames)
            {
                _names[index] = name;
                if (archetype.TryGetHardpoint(PartName.FromName(name), out HardpointInfo hardpointInfo))
                {
                    _infos[index] = hardpointInfo;
                }
                _instances[index] = part;
                index++;
            }
        }
    }

    public void AnalyzeInstance(EngineInstance? instance)
    {
        Destroy();
        if (instance != null)
        {
            CountHardpoints(instance);
            _names = new string?[_count];
            _infos = new HardpointInfo[_count];
            _instances = new EngineInstance?[_count];
            for (int hardpointIndex = 0; hardpointIndex < _count; hardpointIndex++)
            {
                _names[hardpointIndex] = null;
                _instances[hardpointIndex] = null;
            }
            FillHardpoints(instance);
        }
    }
}
