global using static Liberty.Client.LoginMgr_h;

namespace Liberty.Client;

public partial class ServerInfo : IClone<ServerInfo>
{
    public const uint PING_NO_ANSWER = 0xFFFFFFFF;
    public const uint PING_NOT_ASKED = 0xFFFFFFFE;
    public string address = "";
    public uint ip = 0xFFFFFFFF;
    public uint port = 0;
    public StdVector<uint> ports = new();
    public int unknown28 = 0;
    public uint ping = PING_NOT_ASKED;
    public uint enumTime = 0;
    public uint enumCount = 0;
    public int answerCount = 0;
    public bool unknown3C = false;
    public bool enumerating = false;
    public bool lan = false;
    public int unknown40 = 0;
    public string name = "";
    public string description = "";
    public string key = "";
    public string unknown74 = "";
    public uint players = 0;
    public uint maxPlayers = 0;
    public uint version = 0;
    public uint id = 0;
    public bool password = false;
    public bool allowNewPlayers = true;
    public bool allowPvp = true;
    public int unknown98 = 0;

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
        ports.CopyFrom(other.ports);
        unknown28 = other.unknown28;
        ping = other.ping;
        enumTime = other.enumTime;
        enumCount = other.enumCount;
        answerCount = other.answerCount;
        unknown3C = other.unknown3C;
        enumerating = other.enumerating;
        lan = other.lan;
        unknown40 = other.unknown40;
        name = other.name;
        description = other.description;
        key = other.key;
        unknown74 = other.unknown74;
        players = other.players;
        maxPlayers = other.maxPlayers;
        version = other.version;
        id = other.id;
        password = other.password;
        allowNewPlayers = other.allowNewPlayers;
        allowPvp = other.allowPvp;
        unknown98 = other.unknown98;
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
    public StdVector<ServerInfo> servers = new(() => new ServerInfo());
    public StdVector<ServerInfo> addressServers = new(() => new ServerInfo());
    public StdVector<ServerInfo> enumerations = new(() => new ServerInfo());
    public StdVector<ServerInfo> enumerationQueue = new(() => new ServerInfo());
    public float unknown180 = 90.0f;
    public bool connected = false;
    public string accountName = "SinglePlayer";
    public string password = "";
    public bool newPlayer = false;
    public float unknown1AC = 50000.0f;
    public bool loginAnswered = false;
    public byte loginResponse = LOGIN_NONE;
    public OwnerList<CCharacterSet.CharacterInfo> characters = new();
    public uint unknown1C8 = 0;
    public uint failedSaves = 0;
    public float unknown1D0 = 3000.0f;
    public bool charactersAnswered = false;
    public StdVector<NewChar.Faction> newCharacters = new(() => new NewChar.Faction());
    public string characterName { get; set => field = Text.Fit(value, 23); } = "";
    public float unknown218 = 3000.0f;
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
