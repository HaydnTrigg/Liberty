namespace Liberty.Game.Server.Bases;

public class RecordList<T> where T : BroadcastRecord, IBroadcastRecord
{
    public void Add(T record, ClientId client, global::System.Collections.Generic.List<ClientId> clients)
    {
        record.Client = client;
        _records.Add(record);
        Send(record, clients);
    }

    public T? Find(uint id)
    {
        foreach (T record in _records)
        {
            if (record.GetId() == id)
            {
                return record;
            }
        }
        return null;
    }

    public void Remove(uint id, global::System.Collections.Generic.List<ClientId> clients)
    {
        for (int index = 0; index < _records.Count; index++)
        {
            T record = _records[index];
            if (record.GetId() == id)
            {
                foreach (ClientId recipient in clients)
                {
                    if (record.IsFor(recipient))
                    {
                        record.Unsend(recipient);
                    }
                }
                _records.RemoveAt(index);
                record.Delete();
                return;
            }
        }
    }

    public void Update(global::System.Collections.Generic.List<ClientId> clients)
    {
        foreach (T record in _records)
        {
            if (record.Changed)
            {
                Send(record, clients);
                record.Changed = false;
            }
        }
    }

    public void SendAll(ClientId recipient)
    {
        foreach (T record in _records)
        {
            if (record.IsFor(recipient))
            {
                record.Send(recipient);
            }
        }
    }

    public global::System.Collections.Generic.List<T> GetRecords()
    {
        return _records;
    }

    private void Send(T record, global::System.Collections.Generic.List<ClientId> clients)
    {
        foreach (ClientId recipient in clients)
        {
            if (record.IsFor(recipient))
            {
                record.Send(recipient);
            }
        }
    }

    private global::System.Collections.Generic.List<T> _records = new();
}
