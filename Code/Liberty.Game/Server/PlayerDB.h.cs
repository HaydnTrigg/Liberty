
namespace Liberty.Game.Server;

public partial class PlayerDB
{
    public PlayerData this[uint client]
    {
        get
        {
            return data[to_index(client)];
        }
    }

    public bool is_valid(uint client)
    {
        if (client == 0)
        {
            return false;
        }
        uint index = to_index(client);
        if (index >= maxPlayers)
        {
            return false;
        }
        if (data[index].client == 0)
        {
            return false;
        }
        return true;
    }

    public bool is_valid_ship_owner(uint client, uint ship)
    {
        if (is_valid(client))
        {
            if (this[client].ship != ship)
            {
                return false;
            }
            return true;
        }
        return false;
    }

    public uint GetMaxPlayerCount()
    {
        return maxPlayers;
    }

    public uint GetServerID()
    {
        return serverID;
    }

    public string? GetServerSig()
    {
        return serverAccount.GetAccountNameSigChar();
    }

    public string GetMOTD()
    {
        return motd;
    }

    private uint to_index(uint client)
    {
        return client - 1;
    }

    public PlayerData[]? data;
    public uint maxPlayers;
    public uint serverID;
    public bool createAccounts;
    public bool multipleCharacters;
    public CPlayerAccount serverAccount = new();
    public string motd = "";
    public StdMap<string, CAccount?> characters = new(CRuntime.StrICmpOrder);
    public StdMap<string, CAccount?> accounts = new(global::System.Collections.Generic.Comparer<string>.Create((left, right) => CRuntime.WcsICmp(left, right)));
}

public static partial class Globals
{
    public static PlayerDB Players = new();
}
