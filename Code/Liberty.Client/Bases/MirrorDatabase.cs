using System.Collections.Generic;

namespace Liberty.Client.Bases;

public class MirrorDatabase<TRecord> where TRecord : class
{
    private static uint GetKey(TRecord record)
    {
        return record switch
        {
            MissionVendorProperties mission => mission.GetKey(),
            NewsBroadcastProperties news => news.GetKey(),
            CharacterProperties character => character.GetKey(),
            ScriptBehavior behavior => behavior.GetKey(),
            AmbientScriptProperties ambient => ambient.GetKey(),
            _ => throw new global::System.InvalidOperationException("MirrorDatabase: no get_key for " + typeof(TRecord).Name),
        };
    }

    private static TRecord CopyOf(TRecord record)
    {
        return record switch
        {
            MissionVendorProperties mission => (TRecord)(object)mission.Clone(),
            NewsBroadcastProperties news => (TRecord)(object)news.Clone(),
            CharacterProperties character => (TRecord)(object)character.Clone(),
            ScriptBehavior behavior => (TRecord)(object)behavior.Clone(),
            AmbientScriptProperties ambient => (TRecord)(object)ambient.Clone(),
            _ => throw new global::System.InvalidOperationException("MirrorDatabase: no copy for " + typeof(TRecord).Name),
        };
    }

    public void Reset()
    {
        Synchronized = false;
    }

    public TRecord? Find(uint key)
    {
        foreach (TRecord record in Records)
        {
            if (GetKey(record) == key)
            {
                return record;
            }
        }
        return null;
    }

    public int Count()
    {
        return Records.Count;
    }

    public TRecord? RecordAt(int index)
    {
        if (index < 0 || index >= Count())
        {
            return null;
        }
        return Records[index];
    }

    public TRecord RequireRecordAt(int index)
    {
        return RecordAt(index) ?? throw new global::System.InvalidOperationException("MirrorDatabase: no record at the index");
    }

    public bool Remove(uint key)
    {
        for (int recordIndex = 0; recordIndex < Records.Count; recordIndex++)
        {
            if (GetKey(Records[recordIndex]) == key)
            {
                Records.RemoveAt(recordIndex);
                return true;
            }
        }
        return false;
    }

    public void Update(TRecord record)
    {
        Remove(GetKey(record));
        Records.Add(CopyOf(record));
    }

    public void Destroy(uint key)
    {
        if (!Remove(key))
        {
            GameLog.Warning("Cannot find record to remove");
        }
    }

    public void Complete()
    {
        Synchronized = true;
    }

    public bool Synchronize()
    {
        if (LoginManager.WaitForAnswer(ref Synchronized, 5.0f, 60.0f) != WaitResult.Received)
        {
            GameLog.Warning("Synchronization failed");
            Synchronized = false;
        }
        return Synchronized;
    }

    public List<TRecord> Records = [];

    public bool Synchronized = false;
}
