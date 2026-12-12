namespace Liberty.Game.Server;

public class ServerStartupInfo
{
    public IClient? Client;
    public IChatClient? ChatClient;
    public string IniPath = "";
    public int MaxPlayers;
    public int Port;
    public bool AllowPvp;
    public bool AllowNewPlayers;
    public bool MultipleCharacters;

    public ServerStartupInfo Clone()
    {
        ServerStartupInfo copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ServerStartupInfo other)
    {
        Client = other.Client;
        ChatClient = other.ChatClient;
        IniPath = other.IniPath;
        MaxPlayers = other.MaxPlayers;
        Port = other.Port;
        AllowPvp = other.AllowPvp;
        AllowNewPlayers = other.AllowNewPlayers;
        MultipleCharacters = other.MultipleCharacters;
    }

    public void Zero()
    {
        Client = null;
        ChatClient = null;
        IniPath = "";
        MaxPlayers = 0;
        Port = 0;
        AllowPvp = false;
        AllowNewPlayers = false;
        MultipleCharacters = false;
    }
}
