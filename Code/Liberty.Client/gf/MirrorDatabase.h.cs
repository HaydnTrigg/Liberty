
using System.Collections.Generic;
namespace Liberty.Client;

public partial class MirrorDatabase<T> where T : class
{
    private static uint get_key(T record)
    {
        return record switch
        {
            MissionVendorProperties mission => mission.get_key(),
            NewsBroadcastProperties news => news.get_key(),
            CharacterProperties character => character.get_key(),
            ScriptBehavior behavior => behavior.get_key(),
            AmbientScriptProperties ambient => ambient.get_key(),
            _ => throw new global::System.InvalidOperationException("MirrorDatabase: no get_key for " + typeof(T).Name),
        };
    }

    private static T copy_of(T record)
    {
        return record switch
        {
            MissionVendorProperties mission => (T)(object)mission.Clone(),
            NewsBroadcastProperties news => (T)(object)news.Clone(),
            CharacterProperties character => (T)(object)character.Clone(),
            ScriptBehavior behavior => (T)(object)behavior.Clone(),
            AmbientScriptProperties ambient => (T)(object)ambient.Clone(),
            _ => throw new global::System.InvalidOperationException("MirrorDatabase: no copy for " + typeof(T).Name),
        };
    }

    public void reset()
    {
        synchronized = false;
    }

    public T? find(uint key)
    {
        foreach (T record in records)
        {
            if (get_key(record) == key)
            {
                return record;
            }
        }
        return null;
    }

    public int count()
    {
        return records.Count;
    }

    public T? at(int index)
    {
        if (index < 0 || index >= count())
        {
            return null;
        }
        return records[index];
    }

    public bool remove(uint key)
    {
        for (int i = 0; i < records.Count; i++)
        {
            if (get_key(records[i]) == key)
            {
                records.RemoveAt(i);
                return true;
            }
        }
        return false;
    }

    public void update(T record)
    {
        remove(get_key(record));
        records.Add(copy_of(record));
    }

    public void destroy(uint key)
    {
        if (!remove(key))
        {
            GameLog.Warning("Lancer/gf/MirrorDatabase.h(97) : *** WARNING: Cannot find record to remove\n");
        }
    }

    public void complete()
    {
        synchronized = true;
    }

    public bool synchronize()
    {
        if (WaitForAnswer(ref synchronized, 5.0f, 60.0f) != 1)
        {
            GameLog.Warning("Lancer/gf/MirrorDatabase.h(114) : *** WARNING: Synchronization failed\n");
            synchronized = false;
        }
        return synchronized;
    }

    public List<T> records = [];
    public bool synchronized = false;
}
