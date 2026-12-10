
namespace Liberty.Client;

public partial class MirrorDatabase<T> where T : class, IClone<T>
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

    public void clear()
    {
        records.clear();
        reset();
    }

    public void reset()
    {
        synchronized = false;
    }

    public T? find(uint key)
    {
        foreach (var record in records)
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
        return records.size();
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
        for (var it = records.begin(); it != records.end(); ++it)
        {
            if (get_key(it.Value) == key)
            {
                records.erase(it);
                return true;
            }
        }
        return false;
    }

    public void update(T record)
    {
        remove(get_key(record));
        records.push_back(record.Clone());
    }

    public void destroy(uint key)
    {
        if (!remove(key))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Lancer/gf/MirrorDatabase.h", 97,
                "Cannot find record to remove\n");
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
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Lancer/gf/MirrorDatabase.h", 114,
                "Synchronization failed\n");
            synchronized = false;
        }
        return synchronized;
    }

    public StdVector<T> records = new();
    public bool synchronized = false;
}
