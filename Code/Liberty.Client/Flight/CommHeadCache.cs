using System.Collections.Generic;
using Liberty.Client.Interface;

namespace Liberty.Client.Flight;

public class CommHeadCache
{
    public class Entry
    {
        public Costume Costume = new();
        public EngineCharacter? Head;
    }

    public void Clear()
    {
        foreach (CommHeadCache.Entry entry in _heads)
        {
            entry.Head?.Delete();
        }
        _heads.Clear();
    }

    internal List<CommHeadCache.Entry> _heads = [];

    internal static CommHeadCache? s_instance;
    internal static bool s_instanceMade;

    internal static CommHeadCache Instance()
    {
        if (!s_instanceMade)
        {
            s_instance = new CommHeadCache();
            s_instanceMade = true;
        }
        return s_instance!;
    }

    public EngineCharacter? GetOrCreate(in Costume costume)
    {
        foreach (CommHeadCache.Entry cached in _heads)
        {
            if (Costume.IsEqual(cached.Costume, costume))
            {
                return cached.Head;
            }
        }
        CommHeadCache.Entry entry = new CommHeadCache.Entry();
        entry.Costume = costume;
        entry.Head = new EngineCharacter();
        if (!entry.Head.Create(costume))
        {
            entry.Head.Delete();
            entry.Head = null;
        }
        _heads.Add(entry);
        return entry.Head;
    }
}
