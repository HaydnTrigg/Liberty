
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
    public global::System.Collections.Generic.Dictionary<string, CAccount?> characters = new(global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance);
    public global::System.Collections.Generic.Dictionary<string, CAccount?> accounts = new(global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance);
}

public sealed partial class ServerModule
{
    public readonly PlayerDB Players = new();
}
