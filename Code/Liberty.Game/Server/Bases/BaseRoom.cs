using Liberty.Game.Server.Players;

namespace Liberty.Game.Server.Bases;

public class BaseRoom
{
    public BaseRoom(RoomId id, RoomData data)
    {
        _id = id;
        _data = data;
    }

    public RoomId GetId()
    {
        return _id;
    }

    public RoomData GetData()
    {
        return _data;
    }

    public bool HasClients()
    {
        return _clients.Count != 0;
    }

    internal RoomId _id;
    internal RoomData _data;
    internal RecordList<CharacterRecord> _characters = new();
    internal RecordList<BehaviorRecord> _behaviors = new();
    internal RecordList<AmbientScriptRecord> _ambients = new();
    internal global::System.Collections.Generic.List<ClientId> _clients = new();

    public void AddPlayer(ClientId client)
    {
        PlayerData player = ServerModule.Current.Players[client];

        CharacterRecord record = new();
        CharacterProperties properties = record.Properties;
        properties.Id = BaseDatabase.AllocateCharacterId();
        properties.Client = client;
        properties.Room = _id;
        properties.IndividualName = StringId.None;
        properties.Affiliation = ReputationGroupId.None;
        properties.Name = player.GetCharacterName();
        properties.Costume = player.GetCostume();
        properties.Script = BaseDatabase.PlayerFidgetScript;
        properties.Behavior = -1;
        properties.Voice = NicknameId.Create(player.Voice);
        properties.Occupancy = Occupancy.Player;
        properties.Posture = Posture.Stand;

        _characters.Add(record, ClientId.All, _clients);
    }

    public void RemovePlayer(ClientId client)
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

    public uint AddCharacter(CharacterProperties properties, ClientId client)
    {
        CharacterRecord record = new();
        record.Properties.CopyFrom(properties);
        uint character = BaseDatabase.AllocateCharacterId();
        record.Properties.Id = character;

        Posture posture = Posture.None;
        if (properties.Placement.Length != 0)
        {
            CharacterPlacementInfo? placement = GetPlacement(FindPlacement(properties.Placement));
            if (placement != null)
            {
                posture = placement.Posture;
            }
        }
        record.Properties.Occupancy = Occupancy.Npc;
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

    public uint AddBehavior(ScriptBehavior behavior, ClientId client)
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

    public uint AddAmbient(AmbientScriptProperties properties, ClientId client)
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

    public RoomId GetStartRoom()
    {
        foreach (BehaviorRecord record in _behaviors.GetRecords())
        {
            if (record.Behavior.StartRoom != RoomId.None)
            {
                return record.Behavior.StartRoom;
            }
        }
        return RoomId.None;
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

    public void AddClient(ClientId client)
    {
        if (BaseDatabase.AddClientId(_clients, client))
        {
            _characters.SendAll(client);
            ServerModule.Current.Client.SendCompleteCharacterList(client, _id);
            _behaviors.SendAll(client);
            ServerModule.Current.Client.SendCompleteScriptBehaviorList(client, _id);
            _ambients.SendAll(client);
            ServerModule.Current.Client.SendCompleteAmbientScriptList(client, _id);
        }
    }

    public void RemoveClient(ClientId client)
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
