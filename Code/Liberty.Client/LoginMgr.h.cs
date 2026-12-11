global using static Liberty.Client.LoginMgr_h;
using System.Collections.Generic;

namespace Liberty.Client;

public partial class ServerInfo
{
    public const uint PING_NO_ANSWER = 0xFFFFFFFF;
    public const uint PING_NOT_ASKED = 0xFFFFFFFE;
    private static long made;
    public readonly long creationOrder = global::System.Threading.Interlocked.Increment(ref made);
    public string address = "";
    public uint ip = 0xFFFFFFFF;
    public uint port = 0;
    public List<uint> ports = new();
    public bool valid = false;
    public uint ping = PING_NOT_ASKED;
    public long enumTime = 0;
    public uint enumCount = 0;
    public bool enumerating = false;
    public bool lan = false;
    public string name = "";
    public string description = "";
    public string key = "";
    public uint players = 0;
    public uint maxPlayers = 0;
    public uint version = 0;
    public uint id = 0;
    public bool password = false;
    public bool allowNewPlayers = true;
    public bool allowPvp = true;

    public ServerInfo Clone()
    {
        ServerInfo copy = new ServerInfo();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ServerInfo other)
    {
        address = other.address;
        ip = other.ip;
        port = other.port;
        ports.Clear();
        ports.AddRange(other.ports);
        valid = other.valid;
        ping = other.ping;
        enumTime = other.enumTime;
        enumCount = other.enumCount;
        enumerating = other.enumerating;
        lan = other.lan;
        name = other.name;
        description = other.description;
        key = other.key;
        players = other.players;
        maxPlayers = other.maxPlayers;
        version = other.version;
        id = other.id;
        password = other.password;
        allowNewPlayers = other.allowNewPlayers;
        allowPvp = other.allowPvp;
    }
}

public partial class CLoginMgr : global::Liberty.Client.DPClient
{
    public int GetCharacterCount()
    {
        return (int)characters.count();
    }

    public bool CharacterRefused()
    {
        return characterAnswered && !characterVerified;
    }

    public ServerInfo GetServer()
    {
        return server.Clone();
    }

    public ServerInfo server = new();
    public string serverPassword = "";
    public List<ServerInfo> servers = new();
    public List<ServerInfo> addressServers = new();
    public List<ServerInfo> enumerations = new();
    public List<ServerInfo> enumerationQueue = new();
    public bool connected = false;
    public string accountName = "SinglePlayer";
    public bool newPlayer = false;
    public bool loginAnswered = false;
    public byte loginResponse = LOGIN_NONE;
    public OwnerList<CCharacterSet.CharacterInfo> characters = new();
    public uint failedSaves = 0;
    public bool charactersAnswered = false;
    public List<NewChar.Faction> newCharacters = new();
    public string characterName = "";
    public bool characterAnswered = false;
    public bool characterVerified = false;
    public bool listsChanged = false;
    public LoginList logins = new();
    public uint enumerationCount = 0;
}

public static partial class Globals
{
    public const float ANSWER_NOTICE_TIME = 5.0f;
    public const float ANSWER_TIMEOUT = 60.0f;
    public static CLoginMgr loginMgr = null!;
    public static bool useInternet = true;
    public static bool enumerateLan = true;
    public static int connectErrorCode = 0;
}

public static partial class LoginMgr_h
{
    public const int ANSWER_NONE = 0;
    public const int ANSWER_RECEIVED = 1;
    public const int ANSWER_CANCELLED = 2;
    public const int ANSWER_SESSION_FULL = 4;
    public const int ANSWER_CONNECT_FAILED = 5;
    public const int ANSWER_INVALID_PASSWORD = 6;
    public const int CREATE_NAME_TAKEN = 4;
    public const int LOGIN_BANNED = 0;
    public const int LOGIN_IN_USE = 1;
    public const int LOGIN_NO_PLAYER = 2;
    public const int LOGIN_ACCEPTED = 3;
    public const int LOGIN_NONE = 5;
    public const int LOGIN_LOCKED = 7;
}
