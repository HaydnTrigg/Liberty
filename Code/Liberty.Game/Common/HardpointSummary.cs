using System;

namespace Liberty.Game.Common;

public class HardpointSummary
{
    private int _count;
    private string?[]? _names;
    private global::Liberty.Engine.Scene.HardpointInfo[]? _infos;
    private int[]? _instances;
    private int _fillInstance;
    private int _fillArchetype;
    private int _fillIndex;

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
        _names = null;
        _infos = null;
        _instances = null;
        _fillInstance = -1;
        _fillArchetype = -1;
        _fillIndex = 0;
    }

    public void Destroy()
    {
        for (int nameIndex = 0; nameIndex < _count; nameIndex++)
        {
            HeapStrings.Free(ref _names[nameIndex]);
        }
        _names = null;
        _infos = null;
        _instances = null;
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

    private static void CountOneHardpoint(object? context)
    {
        ((HardpointSummary)context)._count++;
    }

    private static void CountHardpointsCallback(int instance, object? context)
    {
        int archetype = EngineHost.Engine.GetInstanceArchetype(instance);
        EngineHost.Hardpoint.EnumerateHardpoints(name => CountOneHardpoint(context), archetype);
        EngineHost.Engine.ReleaseArchetype(archetype);
    }

    private void CountHardpoints(int instance)
    {
        _count = 0;
        CompoundInstances.ForEach(instance, CountHardpointsCallback, this);
    }

    private static void FillNextHardpoint(string? name, object? context)
    {
        HardpointSummary summary = (HardpointSummary)context;

        HeapStrings.Copy(ref summary._names[summary._fillIndex], name);

        if (EngineHost.Hardpoint.RetrieveHardpointInfo(summary._fillArchetype, global::Liberty.Engine.Scene.PartName.FromName(name), out global::Liberty.Engine.Scene.HardpointInfo hardpointInfo))
        {
            summary._infos[summary._fillIndex] = hardpointInfo;
        }
        summary._instances[summary._fillIndex] = summary._fillInstance;
        summary._fillIndex++;
    }

    private static void FillHardpointsCallback(int instance, object? context)
    {
        HardpointSummary summary = (HardpointSummary)context;
        int archetype = EngineHost.Engine.GetInstanceArchetype(instance);

        summary._fillInstance = instance;
        summary._fillArchetype = archetype;
        EngineHost.Hardpoint.EnumerateHardpoints(name => FillNextHardpoint(name, summary), archetype);
        EngineHost.Engine.ReleaseArchetype(archetype);
    }

    private void FillHardpoints(int instance)
    {
        _fillIndex = 0;
        CompoundInstances.ForEach(instance, FillHardpointsCallback, this);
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
        _fillIndex = 0;
        _fillInstance = -1;
        _fillArchetype = -1;
    }
}
