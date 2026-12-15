using System;

namespace Liberty.Game.Common;

public class HardpointSummary
{
    private int _count;
    private string?[] _names = [];
    private global::Liberty.Engine.Scene.HardpointInfo[] _infos = [];
    private int[] _instances = [];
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
            HeapStrings.Free(ref _names[nameIndex]);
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

    public global::Liberty.Engine.Scene.HardpointInfo GetInfo(int index)
    {
        return _infos[index];
    }

    public int GetInstance(int index)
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

    public int FindNameInstance(string? name)
    {
        int index = FindName(name);
        if (index != -1)
        {
            return _instances[index];
        }
        return -1;
    }

    public global::Liberty.Engine.Scene.HardpointInfo? GetInfoByName(string? name)
    {
        global::Liberty.Engine.Scene.HardpointInfo? hardpointInfo = null;
        for (int hardpointIndex = 0; hardpointIndex < _count; hardpointIndex++)
        {
            if (string.Equals(_names[hardpointIndex], name, StringComparison.OrdinalIgnoreCase))
            {
                hardpointInfo = _infos[hardpointIndex];
            }
        }
        return hardpointInfo;
    }

    private void CountHardpoints(int instance)
    {
        _count = 0;
        foreach (int part in CompoundInstances.SelfAndParts(instance))
        {
            int archetype = EngineHost.Engine.GetInstanceArchetype(part);
            EngineHost.Hardpoint.EnumerateHardpoints(_ => _count++, archetype);
            EngineHost.Engine.ReleaseArchetype(archetype);
        }
    }

    private void FillHardpoints(int instance)
    {
        int index = 0;
        foreach (int part in CompoundInstances.SelfAndParts(instance))
        {
            int archetype = EngineHost.Engine.GetInstanceArchetype(part);
            EngineHost.Hardpoint.EnumerateHardpoints(name =>
            {
                HeapStrings.Copy(ref _names[index], name);
                if (EngineHost.Hardpoint.RetrieveHardpointInfo(archetype, global::Liberty.Engine.Scene.PartName.FromName(name), out global::Liberty.Engine.Scene.HardpointInfo hardpointInfo))
                {
                    _infos[index] = hardpointInfo;
                }
                _instances[index] = part;
                index++;
            }, archetype);
            EngineHost.Engine.ReleaseArchetype(archetype);
        }
    }

    public void AnalyzeInstance(int instance)
    {
        Destroy();
        if (instance != -1)
        {
            CountHardpoints(instance);
            _names = new string?[_count];
            _infos = new global::Liberty.Engine.Scene.HardpointInfo[_count];
            _instances = new int[_count];
            for (int hardpointIndex = 0; hardpointIndex < _count; hardpointIndex++)
            {
                _names[hardpointIndex] = null;
                _instances[hardpointIndex] = -1;
            }
            FillHardpoints(instance);
        }
    }
}
