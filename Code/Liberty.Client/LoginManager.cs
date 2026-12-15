using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Network;
using Liberty.Client.Screens;
using Liberty.Files.Ini;
using Liberty.Files.Text;
using Liberty.Game.Server;

namespace Liberty.Client;

public class LoginManager : global::Liberty.Client.Network.SessionClient
{
    public int GetCharacterCount()
    {
        return (int)Characters.Count();
    }

    public bool CharacterRefused()
    {
        return CharacterAnswered && !CharacterAccepted;
    }

    public ServerInfo GetServer()
    {
        return Server.Clone();
    }

    public ServerInfo Server = new();
    public string ServerPassword = "";
    public List<ServerInfo> Servers = new();
    public List<ServerInfo> AddressServers = new();
    public List<ServerInfo> Enumerations = new();
    public List<ServerInfo> EnumerationQueue = new();
    public bool ClientIdReceived = false;
    public string AccountName = "SinglePlayer";
    public bool NewPlayer = false;
    public bool LoginAnswered = false;
    public LoginResponseCode LoginResponse = LoginResponseCode.None;
    public OwnerList<CharacterSet.CharacterInfo> Characters = new();
    public uint FailedSaves = 0;
    public bool CharactersAnswered = false;
    public List<NewCharacterOptions.Faction> NewCharacterFactions = new();
    public string CharacterName = "";
    public bool CharacterAnswered = false;
    public bool CharacterAccepted = false;
    public bool ListsChanged = false;
    public LoginList Logins = new();
    public uint PendingEnumerationCount = 0;

    public LoginManager()
    {
        Logins.Load();
    }

    protected override void Destruct()
    {
        Reset();
        Characters.Delete();
        base.Destruct();
    }

    public void Reset()
    {
        ResetServerLists();
        LoginAnswered = false;
        CharactersAnswered = false;
        CharacterAnswered = false;
        CharacterAccepted = false;
    }

    public void SaveLogin()
    {
        Logins.Current = Server.Id;
        Logins.SetAccount(AccountName);
        Logins.SetTime((int)global::System.DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        Logins.Save();
    }

    public string GetAccountName()
    {
        return AccountName;
    }

    public bool HasLogin(ServerInfo? server)
    {
        ArgumentNullException.ThrowIfNull(server);
        return Logins.Has(server.Id);
    }

    public int GetLoginTime(ServerInfo? server)
    {
        ArgumentNullException.ThrowIfNull(server);
        return Logins.GetTime(server.Id);
    }

    public WaitResult JoinServer(bool logoutFirst)
    {
        if (logoutFirst && ClientIdReceived)
        {
            Logout();
        }
        ClientIdReceived = false;

        string address;
        if (GameMode.IsSinglePlayer())
        {
            GameLog.Notice("Starting single player game.");
            SetLocalServer();
            address = "localpass";
        }
        else
        {
            GameLog.Notice($"MP Connect: Server {Server.Name}, IP {Server.Address}");
            address = $"tcpip, {Server.Address}:";
            if (Server.Port == 0)
            {
                address += string.Join(",", Server.Ports);
            }
            else
            {
                address += Server.Port.ToString(CultureInfo.InvariantCulture);
            }
        }

        string? passwordText = null;
        if (ServerPassword.Length != 0)
        {
            passwordText = ServerPassword;
        }
        ClientMain.Server.Connect(address, passwordText);
        return WaitForAnswer(ref ClientIdReceived, AnswerNoticeTime, AnswerTimeout);
    }

    public void OnConnected(ClientId client)
    {
        Player.ClientId = client;
        ClientIdReceived = true;
    }

    public bool SetServer(ServerInfo? server)
    {
        if (!IsServerValid(server))
        {
            return false;
        }
        Server.CopyFrom(server);
        return true;
    }

    public void SetLocalServer()
    {
        if (ClientIdReceived)
        {
            return;
        }

        Server.Address = "localpass";
        Server.IpAddress = NoIPv4Address;
        Server.Valid = true;
        Server.Ping = 0;
        Server.Players = 0;
        Server.MaxPlayers = 1;
        Server.Version = ClientMain.ClientVersion;
        Server.Name = "";
        Server.Description = "";
        ResetServerLists();
    }

    public void Logout()
    {
        if (Player.ClientId != ClientId.None)
        {
            ClientMain.Server.Disconnect(Player.ClientId);
            ClientMain.ServerConnectionLost = false;
            ClientMain.ServerConnected = false;
            ClientIdReceived = false;
            LoginAnswered = false;
            CharactersAnswered = false;
            Characters.Free();
            CharacterAnswered = false;
            CharacterAccepted = false;
        }
    }

    public WaitResult Login()
    {
        if (!ClientIdReceived)
        {
            return WaitResult.None;
        }

        LoginRequest request = new LoginRequest();
        LoginAnswered = false;
        request.NewAccount = NewPlayer;
        request.Account = FixedField.Text(AccountName, LoginRequest.MaxAccountLength);
        ClientMain.Server.Login(request, Player.ClientId);

        WaitResult result = WaitForAnswer(ref LoginAnswered, AnswerNoticeTime, AnswerTimeout);
        if (result != WaitResult.Received)
        {
            return result;
        }
        if (LoginResponse != LoginResponseCode.Accepted)
        {
            return WaitResult.None;
        }

        if (!GameMode.IsSinglePlayer())
        {
            SaveLogin();
        }
        else if (ClientMain.HasServer)
        {
            if (ClientMain.ZeroDifficultyScale)
            {
                ClientMain.Server.RequestDifficultyScale(0.0f, Player.ClientId);
            }
            else
            {
                ClientMain.Server.RequestDifficultyScale(PerformanceOptions.GetEnumOption(PerformanceOptions.EnumOptionType.DifficultyScale), Player.ClientId);
            }
        }
        return result;
    }

    public void OnLoginResponse(LoginResponsePacket response)
    {
        LoginResponse = response.Result;
        LoginAnswered = true;
    }

    public WaitResult RequestCharacters()
    {
        if (!ClientMain.HasServer)
        {
            return WaitResult.None;
        }

        CharactersAnswered = false;
        Characters.Free();
        ClientMain.Server.RequestCharacterInfo(Player.ClientId, false);
        return WaitForAnswer(ref CharactersAnswered, AnswerNoticeTime, AnswerTimeout);
    }

    public WaitResult CreateNewCharacter(NewCharacterRequest request)
    {
        if (!ClientMain.HasServer)
        {
            return WaitResult.None;
        }

        CharactersAnswered = false;
        Characters.Free();
        ClientMain.Server.CreateNewCharacter(request, Player.ClientId);

        WaitResult result = WaitForAnswer(ref CharactersAnswered, AnswerNoticeTime, AnswerTimeout);
        if (CharactersAnswered && Characters.GetHead() == null)
        {
            result = RequestCharacters();
            if (result == WaitResult.Received)
            {
                result = WaitResult.NameTaken;
            }
        }
        return result;
    }

    public WaitResult DestroyCharacter(in CharacterId id)
    {
        if (!ClientMain.HasServer)
        {
            return WaitResult.None;
        }

        CharactersAnswered = false;
        Characters.Free();
        ClientMain.Server.DestroyCharacter(id, Player.ClientId);
        return WaitForAnswer(ref CharactersAnswered, AnswerNoticeTime, AnswerTimeout);
    }

    public void OnCharacterInfo(CharacterListPacket characterList)
    {
        CharactersAnswered = true;

        MetaNode<CharacterSet.CharacterInfo>? node = null;
        while (characterList.Characters.Traverse(ref node))
        {
            CharacterSet.CharacterInfo character = new CharacterSet.CharacterInfo();
            character.CopyFrom(node.RequiredData);
            Characters.Append(character);
        }

        FailedSaves = characterList.FailedSaves;
    }

    public CharacterSet.CharacterInfo RequireCharacter(int index)
    {
        return GetCharacter(index) ?? throw new InvalidOperationException("The list has no character at the index.");
    }

    public CharacterSet.CharacterInfo? GetCharacter(int index)
    {
        MetaNode<CharacterSet.CharacterInfo>? node = null;
        for (int characterIndex = 0; Characters.Traverse(ref node); characterIndex++)
        {
            if (characterIndex == index)
            {
                return node.Data;
            }
        }
        return null;
    }

    public CharacterSet.CharacterInfo? FindCharacter(in CharacterId id)
    {
        MetaNode<CharacterSet.CharacterInfo>? node = null;
        while (Characters.Traverse(ref node))
        {
            if (node.RequiredData.Id == id)
            {
                return node.Data;
            }
        }
        return null;
    }

    public CharacterSet.CharacterInfo RequireCharacter(in CharacterId id)
    {
        return FindCharacter(id) ?? throw new InvalidOperationException("The list has no character with the id.");
    }

    public CharacterSet.CharacterInfo? FindCharacter(string? name)
    {
        MetaNode<CharacterSet.CharacterInfo>? node = null;
        while (Characters.Traverse(ref node))
        {
            if (node.RequiredData.Name == name)
            {
                return node.Data;
            }
        }
        return null;
    }

    public CharacterSet.CharacterInfo? GetNewGameCharacter()
    {
        MetaNode<CharacterSet.CharacterInfo>? node = null;
        while (Characters.Traverse(ref node))
        {
            if (node.RequiredData.IsRestart)
            {
                return node.Data;
            }
        }
        return null;
    }

    public CharacterSet.CharacterInfo? GetAutosaveCharacter()
    {
        MetaNode<CharacterSet.CharacterInfo>? node = null;
        while (Characters.Traverse(ref node))
        {
            if (node.RequiredData.IsAutoSave)
            {
                return node.Data;
            }
        }
        return null;
    }

    public void LoadNewCharacters()
    {
        NewCharacterFactions.Clear();
        NewCharacterFactions.AddRange(NewCharacterOptions.TheDatabase.Factions);
    }

    public List<NewCharacterOptions.Faction> GetNewCharacters()
    {
        return NewCharacterFactions;
    }

    public bool SelectNamedCharacter()
    {
        CharacterSet.CharacterInfo? found = null;
        MetaNode<CharacterSet.CharacterInfo>? node = null;
        while (Characters.Traverse(ref node))
        {
            CharacterSet.CharacterInfo character = node.RequiredData;
            string name = character.Name;
            if (!GameMode.IsSinglePlayer())
            {
                if (AsciiLowerCaseComparer.Instance.Equals(name, CharacterName))
                {
                    found = character;
                    break;
                }
            }
            else if (string.Equals(CharacterName, "AutoSave", StringComparison.OrdinalIgnoreCase))
            {
                if (character.IsAutoSave)
                {
                    found = character;
                    break;
                }
            }
            else if (AsciiLowerCaseComparer.Instance.Equals(name, CharacterName))
            {
                if (found == null || (found.IsAutoSave && !character.IsAutoSave))
                {
                    found = character;
                }
            }
        }

        if (found != null)
        {
            return SelectCharacter(found);
        }
        return false;
    }

    public bool SelectCharacter(in CharacterId id)
    {
        return SelectCharacter(FindCharacter(id));
    }

    public bool SelectCharacter(CharacterSet.CharacterInfo? character)
    {
        if (character == null)
        {
            return false;
        }

        CharacterAnswered = false;
        CharacterAccepted = false;
        ClientMain.Server.CharacterSelect(character.Id, Player.ClientId);
        WaitForAnswer(ref CharacterAnswered, AnswerNoticeTime, AnswerTimeout);
        if (!CharacterAccepted)
        {
            return false;
        }

        Player.SetVoice(character.Voice);
        Player.SetHullStatus(character.HullStatus);
        Player.SetShipArchetype(character.ShipArchetype);
        Player.SetCollisionGroups(character.CollisionGroups);
        Player.SetEquipment(character.Equipment);
        Player.SetCash((int)character.Money, true);
        Player.SetCommCostume(character.CommCostume);
        if (character.Base.IsValid)
        {
            Player.SetSystem(SystemId.None);
            Player.SetBase(character.Base);
        }
        else
        {
            Player.SetBase(BaseId.None);
            Player.SetSystem(character.System);
        }
        Player.SetLocation(character.Room);
        Player.Name = character.Name.Length < NewCharacterRequest.MaxNameLength + 1 ? character.Name : character.Name[..NewCharacterRequest.MaxNameLength];
        return true;
    }

    public void OnCharacterSelectVerified(CharacterSelectVerifiedPacket answer)
    {
        CharacterAnswered = true;
        if (!answer.Accepted)
        {
            return;
        }
        CharacterAccepted = true;
        Player.SetReputation((int)answer.Vibe);
        if (!GameMode.IsSinglePlayer())
        {
            Reputation.Vibe.SetClientId((int)answer.Vibe, Player.ClientId);
        }
    }

    public void SetCharacterName(string name)
    {
        CharacterName = name is { Length: > NewCharacterRequest.MaxNameLength } ? name[..NewCharacterRequest.MaxNameLength] : name;
    }

    public void ResetServerLists()
    {
        CancelEnumerations();
        Servers.Clear();
        Enumerations.Clear();
        EnumerationQueue.Clear();
        PendingEnumerationCount = 0;

        foreach (ServerInfo server in AddressServers)
        {
            server.Enumerating = false;
            Enumerations.Add(server.Clone());
        }
    }

    public ServerInfo? FindServer(uint id)
    {
        foreach (ServerInfo server in Servers)
        {
            if (server.Id == id)
            {
                return server;
            }
        }
        return null;
    }

    public ServerInfo? FindServer(string key, uint id)
    {
        foreach (ServerInfo server in Servers)
        {
            if (server.Key == key && server.Id == id)
            {
                return server;
            }
        }
        return null;
    }

    public void SetApplicationGuid(ref global::System.Guid guid)
    {
        SetGuid(guid);
    }

    private void AddServer(ServerInfo server)
    {
        if (!IsServerValid(server))
        {
            return;
        }
        foreach (ServerInfo other in Servers)
        {
            if (other.Id == server.Id && other.Key == server.Key)
            {
                return;
            }
        }
        Servers.Add(server.Clone());
        ListsChanged = true;
    }

    private void DropQueuedEnumeration(ServerInfo server)
    {
        int index = EnumerationQueue.FindIndex(queued => SameServer(queued, server));
        if (index != -1)
        {
            EnumerationQueue.RemoveAt(index);
        }
    }

    private void EndEnumeration(ServerInfo server)
    {
        int index = Enumerations.FindIndex(enumeration => enumeration.Enumerating && SameServer(enumeration, server));
        if (index != -1)
        {
            Enumerations.RemoveAt(index);
            PendingEnumerationCount--;
        }
    }

    private void UpdateEnumerations()
    {
        if (EnumerateLan && !IsEnumeratingHosts())
        {
            EnumerateHosts();
        }

        long now = Environment.TickCount64;

        Servers.RemoveAll(server =>
        {
            long elapsed = now - server.EnumerationTime;
            if (!server.Lan || elapsed <= 5000)
            {
                return false;
            }
            server.Ping = ServerInfo.PingNoAnswer;
            ListsChanged = true;
            return elapsed > 30000;
        });

        Enumerations.RemoveAll(enumeration =>
        {
            if (!enumeration.Enumerating || now - enumeration.EnumerationTime < 1000)
            {
                return false;
            }

            if (enumeration.EnumerationsSent < MaxEnumerationTries)
            {
                enumeration.Enumerating = false;
                EnumerationQueue.Add(enumeration.Clone());
            }
            else
            {
                ServerInfo? known = enumeration.Key.Length != 0 ? FindServer(enumeration.Key, enumeration.Id) : null;
                if (known != null)
                {
                    known.Ping = ServerInfo.PingNoAnswer;
                    ListsChanged = true;
                }
            }
            PendingEnumerationCount--;
            return true;
        });

        if (PendingEnumerationCount >= MaxEnumerations)
        {
            return;
        }

        if (Enumerations.Count == 0 && EnumerationQueue.Count != 0)
        {
            foreach (ServerInfo queued in EnumerationQueue)
            {
                queued.Enumerating = false;
                Enumerations.Add(queued.Clone());
                ServerInfo? known = queued.Key.Length != 0 ? FindServer(queued.Key, queued.Id) : null;
                if (known != null)
                {
                    known.Ping = ServerInfo.PingNotAsked;
                    ListsChanged = true;
                }
            }
            EnumerationQueue.Clear();
        }

        foreach (ServerInfo enumeration in Enumerations)
        {
            if (enumeration.Enumerating)
            {
                continue;
            }

            bool enumerated = false;
            foreach (uint port in enumeration.Ports)
            {
                if (EnumerateHost(enumeration.Address, (ushort)port, 2))
                {
                    enumerated = true;
                }
            }
            if (enumerated)
            {
                PendingEnumerationCount++;
                enumeration.Enumerating = true;
            }
            enumeration.EnumerationTime = Environment.TickCount64;
            enumeration.EnumerationsSent++;
            if (PendingEnumerationCount >= MaxEnumerations)
            {
                return;
            }
        }
    }

    public void AddServerAddress(string? address)
    {
        if (address == null)
        {
            return;
        }

        string host = address;
        int colon = host.LastIndexOf(':');
        if (colon != -1)
        {
            int port = LeadingNumber.Integer(host.Substring(colon + 1));
            host = host.Substring(0, colon);

            ServerInfo server = new ServerInfo();
            server.Address = host;
            server.IpAddress = AddressToIP(host);
            server.Ports.Add((uint)port);
            AddressServers.Add(server);
        }
    }

    public bool UpdateServerLists()
    {
        DispatchMessages();
        UpdateEnumerations();

        if (ListsChanged && Environment.TickCount64 - s_lastListChangeTime >= 1000)
        {
            ListsChanged = false;
            s_lastListChangeTime = Environment.TickCount64;
            return true;
        }
        return false;
    }

    public void GetServerList(List<ServerInfo> list, global::System.Func<ServerInfo, ServerInfo, bool> compare, ServerFilterBase filter)
    {
        list.Clear();
        foreach (ServerInfo server in Servers)
        {
            if (filter.Matches(server))
            {
                list.Add(server);
            }
        }

        list.SortAsVisualCpp(compare);
    }

    public override void OnAddHost(global::Liberty.Network.HostAnswer host)
    {
        ServerInfo server = new ServerInfo();
        server.Valid = true;
        server.Ping = host.RoundTrip;
        server.Players = host.Players;
        server.MaxPlayers = host.MaxPlayers;
        server.EnumerationTime = Environment.TickCount64;
        server.Version = 0;
        server.Lan = host.IsLan;
        server.Name = host.Name;
        server.Address = host.Address;
        server.IpAddress = AddressToIP(server.Address);

        if (server.IpAddress == NoIPv4Address)
        {
            return;
        }

        server.Port = host.Port;
        server.RequiresPassword = host.HasPassword;

        if (host.Response.Length != 0)
        {
            byte[] response = new byte[host.Response.Length + 2 + 1];
            host.Response.CopyTo(response, 0);
            string answer = global::System.Text.Encoding.Latin1.GetString(response);

            string? pvpField = NextField(ref answer);
            if (pvpField == null)
            {
                return;
            }
            server.AllowPvp = LeadingNumber.Integer(pvpField) != 0;

            string? newPlayersField = NextField(ref answer);
            if (newPlayersField == null)
            {
                return;
            }
            server.AllowNewPlayers = LeadingNumber.Integer(newPlayersField) != 0;

            string? version = NextField(ref answer);
            if (version == null)
            {
                return;
            }
            server.Version = (uint)LeadingNumber.Integer(version);

            string? id = NextField(ref answer);
            if (id == null)
            {
                return;
            }
            server.Id = (uint)Numbers.ParseInt(global::System.Text.Encoding.Latin1.GetBytes(id));

            string? key = NextField(ref answer);
            if (key == null)
            {
                return;
            }
            server.Key = key;
            byte[] rest = global::System.Text.Encoding.Latin1.GetBytes(answer);
            server.Description = Text.BeforeNul(Text.FromUtf16(rest));
        }

        if (server.Id == ServerInfo.InvalidId)
        {
            return;
        }

        EndEnumeration(server);
        DropQueuedEnumeration(server);

        ServerInfo? known = FindServer(server.Key, server.Id);
        if (known == null)
        {
            AddServer(server);
            return;
        }

        known.AllowPvp = server.AllowPvp;
        known.AllowNewPlayers = server.AllowNewPlayers;
        known.RequiresPassword = server.RequiresPassword;
        known.Description = server.Description;
        known.Name = server.Name;
        known.Players = server.Players;
        known.MaxPlayers = server.MaxPlayers;
        known.Ping = server.Ping < known.Ping ? server.Ping : known.Ping;
        known.EnumerationTime = server.EnumerationTime;
        known.Version = server.Version;
        known.Lan = server.Lan;
        ListsChanged = true;
        known.Enumerating = false;
    }

    public const float AnswerNoticeTime = 5.0f;
    public const float AnswerTimeout = 60.0f;
    public static bool UseInternet = true;
    public static bool EnumerateLan = true;
    public static global::Liberty.Network.ConnectResult ConnectError = global::Liberty.Network.ConnectResult.Ok;
    public static LoginManager Instance { get => field ?? throw new InvalidOperationException("There is no login manager."); private set; }
    public static WaitResult WaitForAnswer(ref bool answered, float noticeTime, float timeout)
    {
        WaitResult result = WaitResult.Received;
        ConnectError = global::Liberty.Network.ConnectResult.Ok;
        double start = Timing.Read();

        if (!GameMode.IsSinglePlayer())
        {
            GeneralDialogs.OpenBlocking();
        }
        while (!answered && !ClientMain.ServerConnectionLost && ConnectError == global::Liberty.Network.ConnectResult.Ok && ClientMain.HasServer)
        {
            ClientMain.Server.Update();
            if (Timing.Read() - start > (GameMode.IsSinglePlayer() ? timeout : noticeTime))
            {
                break;
            }
        }
        if (!GameMode.IsSinglePlayer())
        {
            GeneralDialogs.CloseBlocking();
        }

        if (!GameMode.IsSinglePlayer() && !answered && !ClientMain.ServerConnectionLost && ConnectError == global::Liberty.Network.ConnectResult.Ok)
        {
            GeneralDialogs.OpenNetworkOperation(GeneralDialogs.IdsNetworkOperation);
            while (!answered && !ClientMain.ServerConnectionLost && ConnectError == global::Liberty.Network.ConnectResult.Ok)
            {
                int exitCode = 0;
                if (!GeneralDialogs.IsNetworkOperationOpen() || !ClientMain.PumpMessages(ref exitCode))
                {
                    result = WaitResult.Cancelled;
                    break;
                }
                if (!ClientMain.HasServer)
                {
                    result = WaitResult.None;
                    break;
                }
                ClientMain.Server.Update();
                if (Timing.Read() - start > timeout)
                {
                    result = WaitResult.None;
                    break;
                }
                WindowManager.Update(FrameTiming.GetDelta());
                if (DisplayManager.BeginScene())
                {
                    WindowManager.Draw();
                    DisplayManager.EndScene();
                    DisplayManager.SwapBuffers();
                }
            }
            GeneralDialogs.CloseNetworkOperation();
        }

        if (ClientMain.ServerConnectionLost)
        {
            result = WaitResult.None;
        }
        if (ConnectError != global::Liberty.Network.ConnectResult.Ok)
        {
            if (ConnectError == global::Liberty.Network.ConnectResult.InvalidPassword)
            {
                result = WaitResult.InvalidPassword;
            }
            else if (ConnectError == global::Liberty.Network.ConnectResult.SessionFull)
            {
                result = WaitResult.SessionFull;
            }
            else
            {
                result = WaitResult.ConnectFailed;
            }
        }
        else if (result == WaitResult.Cancelled && !GameMode.IsSinglePlayer() && !Intro.InServerSelect())
        {
            ListServer.Disconnect();
            Intro.SetReturnMode(IntroReturnMode.ServerList);
            KeyMap.SendEvent(UserCommand.ExitGame, false);
        }
        return result;
    }

    public static bool IsServerValid([NotNullWhen(true)] ServerInfo? server)
    {
        ArgumentNullException.ThrowIfNull(server);
        return server.Valid;
    }

    internal const uint NoIPv4Address = 0xFFFFFFFF;
    internal const uint MaxEnumerationTries = 5;
    internal const uint MaxEnumerations = 5;
    internal static long s_lastListChangeTime = 0;

    internal static string? NextField(ref string text)
    {
        int terminator = text.IndexOf('\0');
        int end = (terminator < 0 ? text : text.Substring(0, terminator)).IndexOf(':');
        if (end == -1)
        {
            return null;
        }
        string fieldText = text.Substring(0, end);
        text = text.Substring(end + 1);
        return fieldText;
    }

    internal static bool SameServer(ServerInfo first, ServerInfo second)
    {
        return (first.Key.Length != 0 && first.Key == second.Key && first.Id == second.Id) ||
            (first.Port != 0 && first.Address == second.Address && first.Port == second.Port);
    }

    internal static uint AddressToIP(string address)
    {
        return IPAddress.TryParse(address, out IPAddress? parsed) && parsed.AddressFamily == AddressFamily.InterNetwork
            ? BinaryPrimitives.ReadUInt32BigEndian(parsed.GetAddressBytes())
            : NoIPv4Address;
    }

    public static void Create()
    {
        Instance = new LoginManager();
    }

    public static void Destroy()
    {
        Instance.Delete();
    }
}
