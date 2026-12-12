using System.Collections.Generic;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class MissionNagList
{
    public MissionNagList()
    {
        Quiet = false;
    }

    public void DeleteObjects()
    {
        foreach (MissionNag? @object in Objects.Values)
        {
            @object?.Delete();
        }
        Objects.Clear();
    }

    public SortedDictionary<uint, MissionNag?> Objects = new();

    public bool Quiet;

    public void HandleMessage(int message, object? data)
    {
        if (message == (int)ControllerMessage.SystemEnter)
        {
            SystemEnterMessage enter = (SystemEnterMessage)data!;
            foreach (KeyValuePair<uint, MissionNag?> objectEntry in Objects)
            {
                if (objectEntry.Value!.Client == enter.Client)
                {
                    objectEntry.Value.System = enter.System;
                }
            }
        }

        if (Quiet)
        {
            return;
        }

        uint? current = null;
        while (true)
        {
            uint? next = null;
            foreach (uint id in Objects.Keys)
            {
                if (current == null || id > current)
                {
                    next = id;
                    break;
                }
            }
            if (next == null)
            {
                break;
            }
            current = next;

            MissionNag? nag = Objects[next.Value];
            if (nag!.Wants(message))
            {
                nag.HandleEvent(message, data);
                if (nag.Done)
                {
                    nag.Delete();
                    Objects.Remove(next.Value);
                }
            }
        }
    }

    public void Add(uint id, MissionNag? missionObject)
    {
        uint key = id;
        bool found = Objects.TryGetValue(key, out MissionNag? existing);
        if (found)
        {
            existing?.Delete();
            Objects.Remove(key);
        }

        if (!Objects.TryAdd(id, missionObject))
        {
            missionObject?.Delete();
        }
    }
}
