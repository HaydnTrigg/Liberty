using Liberty.Game.Server.Players;

namespace Liberty.Game.Server.Bases;

public class BaseRoom
{
    public BaseRoom(uint id, RoomData? data)
    {
        _id = id;
        _data = data;
    }

    public uint GetId()
    {
        return _id;
    }

    public RoomData? GetData()
    {
        return _data;
    }

    public bool HasClients()
    {
        return _clients.Count != 0;
    }

    internal uint _id;
    internal RoomData? _data;
    internal RecordList<CharacterRecord> _characters = new();
    internal RecordList<BehaviorRecord> _behaviors = new();
    internal RecordList<AmbientScriptRecord> _ambients = new();
    internal global::System.Collections.Generic.List<uint> _clients = new();

    public void AddPlayer(uint client)
    {
        PlayerData player = ServerModule.Current.Players[client];

        CharacterRecord record = new();
        CharacterProperties properties = record.Properties;
        properties.Id = BaseDatabase.AllocateCharacterId();
        properties.Client = client;
        properties.Room = _id;
        properties.IndividualName = 0;
        properties.Affiliation = -1;
        properties.Name = player.GetCharacterName();
        properties.Costume = player.GetCostume();
        properties.Script = BaseDatabase.PlayerFidgetScript;
        properties.Behavior = -1;
        properties.Voice = NicknameId.Create(player.Voice);
        properties.Occupancy = 1;
        properties.Posture = 0;

        _characters.Add(record, 0, _clients);
    }

    public void RemovePlayer(uint client)
    {
        foreach (CharacterRecord record in _characters.GetRecords())
        {
            if (record.Properties.Client == client)
            {
                uint character = record.GetId();
                RemoveCharacter(character);
                return;
            }
        }
    }

    public uint AddCharacter(CharacterProperties properties, uint client)
    {
        CharacterRecord record = new();
        record.Properties.CopyFrom(properties);
        uint character = BaseDatabase.AllocateCharacterId();
        record.Properties.Id = character;

        int posture = -1;
        if (properties.Placement.Length != 0)
        {
            CharacterPlacementInfo? placement = GetPlacement(FindPlacement(properties.Placement));
            if (placement != null)
            {
                posture = placement.Posture;
            }
        }
        record.Properties.Occupancy = 0;
        record.Properties.Posture = posture;

        _characters.Add(record, client, _clients);
        return character;
    }

    public void RemoveCharacter(uint character)
    {
        _characters.Remove(character, _clients);
        BaseDatabase.FreeCharacterId(character);
    }

    public CharacterRecord? FindCharacter(uint character)
    {
        return _characters.Find(character);
    }

    public uint AddBehavior(ScriptBehavior behavior, uint client)
    {
        BehaviorRecord record = new();
        record.Behavior.CopyFrom(behavior);
        uint added = (uint)ServerModule.Current._behaviorIds.Allocate();
        record.Behavior.Id = added;
        _behaviors.Add(record, client, _clients);
        return added;
    }

    public void RemoveBehavior(uint behavior)
    {
        _behaviors.Remove(behavior, _clients);
        ServerModule.Current._behaviorIds.Free(behavior);
    }

    public uint AddAmbient(AmbientScriptProperties properties, uint client)
    {
        AmbientScriptRecord record = new();
        record.Properties.CopyFrom(properties);
        uint added = (uint)ServerModule.Current._ambientIds.Allocate();
        record.Properties.Id = added;
        _ambients.Add(record, client, _clients);
        return added;
    }

    public void RemoveAmbient(uint ambient)
    {
        _ambients.Remove(ambient, _clients);
        ServerModule.Current._ambientIds.Free(ambient);
    }

    public uint GetStartRoom()
    {
        foreach (BehaviorRecord record in _behaviors.GetRecords())
        {
            if (record.Behavior.StartRoom != 0)
            {
                return record.Behavior.StartRoom;
            }
        }
        return 0;
    }

    public int GetPlacementCount()
    {
        return _data.Placements.Count();
    }

    public int FindPlacement(string? name)
    {
        for (int placementIndex = 0; placementIndex < GetPlacementCount(); placementIndex++)
        {
            string? placement = _data.Placements[placementIndex].Name;
            if (placement != null && string.Equals(placement, name, global::System.StringComparison.OrdinalIgnoreCase))
            {
                return placementIndex;
            }
        }
        return -1;
    }

    public CharacterPlacementInfo? GetPlacement(int index)
    {
        if (index < 0 || index >= GetPlacementCount())
        {
            return null;
        }
        return _data.Placements[index];
    }

    public void AddClient(uint client)
    {
        if (BaseDatabase.AddClientId(_clients, client))
        {
            _characters.SendAll(client, _id);
            _behaviors.SendAll(client, _id);
            _ambients.SendAll(client, _id);
        }
    }

    public void RemoveClient(uint client)
    {
        BaseDatabase.RemoveClientId(_clients, client);
    }

    public void Update()
    {
        _characters.Update(_clients);
        _behaviors.Update(_clients);
        _ambients.Update(_clients);
    }
}
