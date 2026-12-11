
namespace Liberty.Game.Server;

public partial class BroadcastRecord
{
    public bool is_for(uint to)
    {
        return to == 0 || client == 0 || client == to;
    }

    public uint client = 0;
    public bool changed = false;
}

public partial class CharacterRecord : BroadcastRecord, IBroadcastRecord
{
    public uint get_id()
    {
        return properties.id;
    }

    public CharacterProperties properties = new();
}

public partial class BehaviorRecord : BroadcastRecord, IBroadcastRecord
{
    public uint get_id()
    {
        return behavior.id;
    }

    public ScriptBehavior behavior = new();

    protected virtual void Destruct()
    {
        behavior.Delete();
    }

    public void Delete() => Destruct();
}

public partial class AmbientScriptRecord : BroadcastRecord, IBroadcastRecord
{
    public uint get_id()
    {
        return properties.id;
    }

    public AmbientScriptProperties properties = new();
}

public partial class MissionComputerRecord : BroadcastRecord, IBroadcastRecord
{
    public uint get_id()
    {
        return properties.id;
    }

    public MissionVendorProperties properties = new();

    protected virtual void Destruct()
    {
        properties.Delete();
    }

    public void Delete() => Destruct();
}

public partial class NewsBroadcastRecord : BroadcastRecord, IBroadcastRecord
{
    public uint get_id()
    {
        return properties.id;
    }

    public NewsBroadcastProperties properties = new();

    protected virtual void Destruct()
    {
        properties.Delete();
    }

    public void Delete() => Destruct();
}

public interface IBroadcastRecord
{
    uint get_id();
    void send(uint to);
    void unsend(uint to);
    static abstract void send_complete(uint to, uint place);

    void Delete()
    {
    }
}

public partial class RecordList<T> where T : BroadcastRecord, IBroadcastRecord
{
    public void add(T record, uint client, global::System.Collections.Generic.List<uint> clients)
    {
        record.client = client;
        records.Add(record);
        send(record, clients);
    }

    public T? find(uint id)
    {
        foreach (T record in records)
        {
            if (record.get_id() == id)
            {
                return record;
            }
        }
        return null;
    }

    public void remove(uint id, global::System.Collections.Generic.List<uint> clients)
    {
        for (int index = 0; index < records.Count; index++)
        {
            T record = records[index];
            if (record.get_id() == id)
            {
                foreach (uint to in clients)
                {
                    if (record.is_for(to))
                    {
                        record.unsend(to);
                    }
                }
                records.RemoveAt(index);
                record.Delete();
                return;
            }
        }
    }

    public void update(global::System.Collections.Generic.List<uint> clients)
    {
        foreach (T record in records)
        {
            if (record.changed)
            {
                send(record, clients);
                record.changed = false;
            }
        }
    }

    public void send_all(uint to, uint place)
    {
        foreach (T record in records)
        {
            if (record.is_for(to))
            {
                record.send(to);
            }
        }
        T.send_complete(to, place);
    }

    public global::System.Collections.Generic.List<T> get_records()
    {
        return records;
    }

    private void send(T record, global::System.Collections.Generic.List<uint> clients)
    {
        foreach (uint to in clients)
        {
            if (record.is_for(to))
            {
                record.send(to);
            }
        }
    }

    private global::System.Collections.Generic.List<T> records = new();
}

public partial class BaseRoom
{

    public BaseRoom(uint id, RoomData? data)
    {
        this.id = id;
        this.data = data;
    }

    public uint get_id()
    {
        return id;
    }

    public RoomData? get_data()
    {
        return data;
    }

    public bool has_clients()
    {
        return clients.Count != 0;
    }

    internal uint id;
    internal RoomData? data;
    internal RecordList<CharacterRecord> characters = new();
    internal RecordList<BehaviorRecord> behaviors = new();
    internal RecordList<AmbientScriptRecord> ambients = new();
    internal global::System.Collections.Generic.List<uint> clients = new();
}

public partial class BaseInfo
{

    public uint get_id()
    {
        return id;
    }

    public global::System.Collections.Generic.List<BaseRoom> get_rooms()
    {
        return rooms;
    }

    public bool has_clients()
    {
        return clients.Count != 0;
    }

    public BaseData? data;
    internal uint id;
    internal global::System.Collections.Generic.List<BaseRoom> rooms = new();
    internal RecordList<MissionComputerRecord> missions = new();
    internal RecordList<NewsBroadcastRecord> news = new();
    internal global::System.Collections.Generic.List<uint> clients = new();
}

public partial class BaseDB
{

    internal global::System.Collections.Generic.List<BaseInfo> bases = new();
    internal global::System.Collections.Generic.SortedDictionary<uint, BaseInfo> baseMap = new();
    internal global::System.Collections.Generic.SortedDictionary<uint, BaseRoom> roomMap = new();
    internal global::System.Collections.Generic.Dictionary<uint, BaseRoom> characterMap = new();
    internal global::System.Collections.Generic.Dictionary<uint, BaseRoom> behaviorMap = new();
    internal global::System.Collections.Generic.Dictionary<uint, BaseInfo> missionMap = new();
    internal global::System.Collections.Generic.Dictionary<uint, BaseInfo> newsMap = new();
    internal global::System.Collections.Generic.Dictionary<uint, BaseRoom> ambientMap = new();
}
