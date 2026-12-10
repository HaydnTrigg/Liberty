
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
    public T add(T record, uint client, StdVector<uint> clients)
    {
        record.client = client;
        T added = records.emplace_back(record);
        send(added, clients);
        return added;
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

    public void remove(uint id, StdVector<uint> clients)
    {
        for (StdVector<T>.Iterator it = records.begin(); it != records.end(); ++it)
        {
            T record = it.Value;
            if (record.get_id() == id)
            {
                foreach (uint to in clients)
                {
                    if (record.is_for(to))
                    {
                        record.unsend(to);
                    }
                }
                records.erase(it);
                record.Delete();
                return;
            }
        }
    }

    public void update(StdVector<uint> clients)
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

    public int count(uint to)
    {
        int n = 0;
        foreach (T record in records)
        {
            if (record.is_for(to))
            {
                n++;
            }
        }
        return n;
    }

    public StdVector<T> get_records()
    {
        return records;
    }

    private void send(T record, StdVector<uint> clients)
    {
        foreach (uint to in clients)
        {
            if (record.is_for(to))
            {
                record.send(to);
            }
        }
    }

    private StdVector<T> records = new();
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
        return !clients.empty();
    }

    internal uint id;
    internal RoomData? data;
    internal RecordList<CharacterRecord> characters = new();
    internal RecordList<BehaviorRecord> behaviors = new();
    internal RecordList<AmbientScriptRecord> ambients = new();
    internal StdVector<uint> clients = new();
}

public partial class BaseInfo
{

    public uint get_id()
    {
        return id;
    }

    public StdVector<BaseRoom> get_rooms()
    {
        return rooms;
    }

    public bool has_clients()
    {
        return !clients.empty();
    }

    public BaseData? data;
    internal uint id;
    internal StdVector<BaseRoom> rooms = new();
    internal RecordList<MissionComputerRecord> missions = new();
    internal RecordList<NewsBroadcastRecord> news = new();
    internal StdVector<uint> clients = new();
}

public partial class BaseDB
{

    internal StdVector<BaseInfo> bases = new();
    internal StdMap<uint, BaseInfo?> baseMap = new();
    internal StdMap<uint, BaseRoom?> roomMap = new();
    internal StdMap<uint, BaseRoom?> characterMap = new();
    internal StdMap<uint, BaseRoom?> behaviorMap = new();
    internal StdMap<uint, BaseInfo?> missionMap = new();
    internal StdMap<uint, BaseInfo?> newsMap = new();
    internal StdMap<uint, BaseRoom?> ambientMap = new();
}
