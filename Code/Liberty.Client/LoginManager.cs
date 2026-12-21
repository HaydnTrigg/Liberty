using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Network;
using Liberty.Client.Screens;
using Liberty.Client.Test;
using Liberty.Files.Ini;
using Liberty.Files.Text;
using Liberty.Game.Server;
using Liberty.Network;

namespace Liberty.Client;

public class LoginManager
{
    public int GetCharacterCount() => Characters.Count;

    public bool CharacterRefused() => CharacterAnswered && !CharacterAccepted;

    public ServerInfo GetServer() => Server.Clone();

    public readonly ServerInfo Server = new();
    public string ServerPassword = "";
    public readonly List<ServerInfo> Servers = new();
    public readonly List<ServerInfo> AddressServers = new();
    public readonly List<ServerInfo> Enumerations = new();
    public readonly List<ServerInfo> EnumerationQueue = new();
    public bool ClientIdReceived;
    public string AccountName = "SinglePlayer";
    public bool NewPlayer;
    public bool LoginAnswered;
    public LoginResponseCode LoginResponse = LoginResponseCode.None;
    public readonly List<CharacterSet.CharacterInfo> Characters = [];
    public uint FailedSaves;
    public bool CharactersAnswered;
    public readonly List<NewCharacterOptions.Faction> NewCharacterFactions = new();
    public string CharacterName = "";
    public bool CharacterAnswered;
    public bool CharacterAccepted;
    public bool ListsChanged;
    public readonly LoginList Logins = new();
    public uint PendingEnumerationCount;
    private ServerFinder _finder = new(NetworkApplication.ApplicationId);
    private CancellationTokenSource _listingStop = new();
    private Task<ListedServer[]>? _listing;

    public LoginManager() => Logins.Load();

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
        Logins.SetTime((int)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        Logins.Save();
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
            Log.Notice("Starting single player game.");
            SetLocalServer();
            address = "localpass";
        }
        else
        {
            Log.Notice($"MP Connect: Server {Server.Name}, IP {Server.Address}");
            address = $"tcpip, {string.Join(RemoteServer.RemoteGameServer.HostSeparator, Server.Hosts)}:";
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
        Server.IpAddress = IPAddress.None;
        Server.FallbackAddress = "";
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
            Characters.Clear();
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
            if (!TestDriver.IsRunning())
            {
                SaveLogin();
            }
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
        Characters.Clear();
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
        Characters.Clear();
        ClientMain.Server.CreateNewCharacter(request, Player.ClientId);

        WaitResult result = WaitForAnswer(ref CharactersAnswered, AnswerNoticeTime, AnswerTimeout);
        if (CharactersAnswered && Characters.Count == 0)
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
        Characters.Clear();
        ClientMain.Server.DestroyCharacter(id, Player.ClientId);
        return WaitForAnswer(ref CharactersAnswered, AnswerNoticeTime, AnswerTimeout);
    }

    public void OnCharacterInfo(CharacterListPacket characterList)
    {
        CharactersAnswered = true;

        foreach (CharacterSet.CharacterInfo listed in characterList.Characters)
        {
            CharacterSet.CharacterInfo character = new CharacterSet.CharacterInfo();
            character.CopyFrom(listed);
            Characters.Add(character);
        }

        FailedSaves = characterList.FailedSaves;
    }

    public CharacterSet.CharacterInfo RequireCharacter(int index) =>
        GetCharacter(index) ?? throw new InvalidOperationException("The list has no character at the index.");

    public CharacterSet.CharacterInfo? GetCharacter(int index) => index >= 0 && index < Characters.Count ? Characters[index] : null;

    public CharacterSet.CharacterInfo? FindCharacter(in CharacterId id)
    {
        CharacterId wanted = id;
        return Characters.Find(character => character.Id == wanted);
    }

    public CharacterSet.CharacterInfo RequireCharacter(in CharacterId id) =>
        FindCharacter(id) ?? throw new InvalidOperationException("The list has no character with the id.");

    public CharacterSet.CharacterInfo? FindCharacter(string? name) => Characters.Find(character => character.Name == name);

    public CharacterSet.CharacterInfo? GetNewGameCharacter() => Characters.Find(character => character.IsRestart);

    public CharacterSet.CharacterInfo? GetAutosaveCharacter() => Characters.Find(character => character.IsAutoSave);

    public void LoadNewCharacters()
    {
        NewCharacterFactions.Clear();
        NewCharacterFactions.AddRange(NewCharacterOptions.TheDatabase.Factions);
    }

    public bool SelectNamedCharacter()
    {
        CharacterSet.CharacterInfo? found = null;
        foreach (CharacterSet.CharacterInfo character in Characters)
        {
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

    public bool SelectCharacter(in CharacterId id) => SelectCharacter(FindCharacter(id));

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

        Player.Voice = character.Voice;
        Player.HullStatus = character.HullStatus;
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
        Player.Location = character.Room;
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
        Player.Reputation = (int)answer.Vibe;
        if (!GameMode.IsSinglePlayer())
        {
            Reputation.Vibe.SetClientId((int)answer.Vibe, Player.ClientId);
        }
    }

    public void SetCharacterName(string name) =>
        CharacterName = name is { Length: > NewCharacterRequest.MaxNameLength } ? name[..NewCharacterRequest.MaxNameLength] : name;

    public void ResetServerLists()
    {
        _finder.Cancel();
        Servers.Clear();
        Enumerations.Clear();
        EnumerationQueue.Clear();
        PendingEnumerationCount = 0;

        foreach (ServerInfo server in AddressServers)
        {
            server.Enumerating = false;
            Enumerations.Add(server.Clone());
        }

        _listingStop.Cancel();
        _listingStop.Dispose();
        _listingStop = new CancellationTokenSource();
        _listing = UseInternet && ListServerClient.Create(ListServerAddress) is { } client ? FetchListAsync(client, _listingStop.Token) : null;
    }

    private static async Task<ListedServer[]> FetchListAsync(ListServerClient client, CancellationToken cancellation)
    {
        using (client)
        {
            try
            {
                return await client.FetchAsync(cancellation).ConfigureAwait(false);
            }
            catch (Exception exception) when (ListServerClient.IsFailure(exception))
            {
                if (!cancellation.IsCancellationRequested)
                {
                    Log.Warning($"Cannot read the server list of the list server {client.Address}: {exception.Message}");
                }
                return [];
            }
        }
    }

    private void AddListedServers()
    {
        if (_listing is not { IsCompleted: true } listing)
        {
            return;
        }
        _listing = null;
        foreach (ListedServer listed in listing.IsCompletedSuccessfully ? listing.Result : [])
        {
            ServerInfo server = new()
            {
                Valid = true,
                Guid = listed.Guid,
                Port = listed.Port,
                Name = listed.Name ?? "",
                Description = listed.Description ?? "",
                Players = (uint)Math.Max(listed.Players, 0),
                MaxPlayers = (uint)Math.Max(listed.MaxPlayers, 0),
                RequiresPassword = listed.HasPassword,
                AllowPvp = listed.AllowPvp,
                AllowNewPlayers = listed.AllowNewPlayers,
                Version = listed.Version,
                Id = listed.Id,
                Key = listed.Key ?? "",
            };
            server.SetAddress(listed.Ipv4 ?? "");
            server.SetAddress(listed.Ipv6 ?? "");
            server.Ports.Add(listed.Port);
            if (server.IpAddress.Equals(IPAddress.None) || server.Id == ServerInfo.InvalidId || FindServer(server.Key, server.Id) != null)
            {
                continue;
            }
            AddServer(server);
            if (!Enumerations.Exists(enumeration => SameServer(enumeration, server)))
            {
                Enumerations.Add(server.Clone());
            }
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

    public void SetApplicationGuid(Guid guid)
    {
        if (guid != _finder.Application)
        {
            _finder.Dispose();
            _finder = new ServerFinder(guid);
        }
    }

    public void Cleanup()
    {
        _listingStop.Cancel();
        _finder.Dispose();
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
        if (EnumerateLan && !_finder.IsEnumeratingLan)
        {
            _finder.EnumerateLan();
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
                if ((enumeration.Key.Length != 0 ? FindServer(enumeration.Key, enumeration.Id) : null) is { } known)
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
                if ((queued.Key.Length != 0 ? FindServer(queued.Key, queued.Id) : null) is { } known)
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
            foreach (string host in enumeration.Hosts)
            {
                foreach (uint port in enumeration.Ports)
                {
                    if (_finder.EnumerateHost(host, (ushort)port, 2))
                    {
                        enumerated = true;
                    }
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

        if (NetworkAddress.TrySplit(address, out string host, out int port) && port != 0)
        {
            ServerInfo server = new ServerInfo();
            server.SetAddress(host);
            server.Ports.Add((uint)port);
            AddressServers.Add(server);
        }
    }

    public bool UpdateServerLists()
    {
        _finder.Poll(AddHost);
        AddListedServers();
        UpdateEnumerations();

        if (ListsChanged && Environment.TickCount64 - s_lastListChangeTime >= 1000)
        {
            ListsChanged = false;
            s_lastListChangeTime = Environment.TickCount64;
            return true;
        }
        return false;
    }

    public void GetServerList(List<ServerInfo> list, Func<ServerInfo, ServerInfo, bool> compare, ServerFilterBase filter)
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

    private void AddHost(HostAnswer host)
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
        server.SetAddress(host.Address);

        if (server.IpAddress.Equals(IPAddress.None))
        {
            return;
        }

        server.Port = host.Port;
        server.RequiresPassword = host.HasPassword;

        if (host.Response.Length != 0)
        {
            byte[] response = new byte[host.Response.Length + 2 + 1];
            host.Response.CopyTo(response, 0);
            string answer = Encoding.Latin1.GetString(response);

            if (NextField(ref answer) is not { } pvpField)
            {
                return;
            }
            server.AllowPvp = Numbers.ParseClampedInt(pvpField) != 0;

            if (NextField(ref answer) is not { } newPlayersField)
            {
                return;
            }
            server.AllowNewPlayers = Numbers.ParseClampedInt(newPlayersField) != 0;

            if (NextField(ref answer) is not { } version)
            {
                return;
            }
            server.Version = (uint)Numbers.ParseClampedInt(version);

            if (NextField(ref answer) is not { } id)
            {
                return;
            }
            server.Id = (uint)Numbers.ParseInt(id);

            if (NextField(ref answer) is not { } key)
            {
                return;
            }
            server.Key = key;
            byte[] rest = Encoding.Latin1.GetBytes(answer);
            server.Description = Text.BeforeNul(Text.FromUtf16(rest));
        }

        if (server.Id == ServerInfo.InvalidId)
        {
            return;
        }

        EndEnumeration(server);
        DropQueuedEnumeration(server);

        if (FindServer(server.Key, server.Id) is not { } known)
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
        known.SetAddress(server.Address);
        ListsChanged = true;
        known.Enumerating = false;
    }

    public const float AnswerNoticeTime = 5.0f;
    public const float AnswerTimeout = 60.0f;
    public static bool UseInternet = true;
    public static string ListServerAddress = "";
    public static bool EnumerateLan = true;
    public static ConnectResult ConnectError;
    public static LoginManager Instance { get => field ?? throw new InvalidOperationException("There is no login manager."); private set; }
    public static WaitResult WaitForAnswer(ref bool answered, float noticeTime, float timeout)
    {
        WaitResult result = WaitResult.Received;
        ConnectError = ConnectResult.Ok;
        double start = Timing.Read();

        if (!GameMode.IsSinglePlayer())
        {
            GeneralDialogs.OpenBlocking();
        }
        while (!answered && !ClientMain.ServerConnectionLost && ConnectError == ConnectResult.Ok && ClientMain.HasServer)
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

        if (!GameMode.IsSinglePlayer() && !answered && !ClientMain.ServerConnectionLost && ConnectError == ConnectResult.Ok)
        {
            GeneralDialogs.OpenNetworkOperation(GeneralDialogs.IdsNetworkOperation);
            while (!answered && !ClientMain.ServerConnectionLost && ConnectError == ConnectResult.Ok)
            {
                if (!GeneralDialogs.IsNetworkOperationOpen() || !ClientMain.PumpMessages())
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
        if (ConnectError != ConnectResult.Ok)
        {
            if (ConnectError == ConnectResult.InvalidPassword)
            {
                result = WaitResult.InvalidPassword;
            }
            else if (ConnectError == ConnectResult.SessionFull)
            {
                result = WaitResult.SessionFull;
            }
            else
            {
                result = WaitResult.ConnectFailed;
            }
        }
        else if (result == WaitResult.Cancelled && !GameMode.IsSinglePlayer() && !Intro.InServerSelect)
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

    internal const uint MaxEnumerationTries = 5;
    internal const uint MaxEnumerations = 5;
    internal static long s_lastListChangeTime;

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

    internal static bool SameServer(ServerInfo first, ServerInfo second) =>
        (first.Guid != Guid.Empty && first.Guid == second.Guid) ||
        (first.Key.Length != 0 && first.Key == second.Key && first.Id == second.Id) ||
            (first.Port != 0 && first.Address == second.Address && first.Port == second.Port);

    internal static IPAddress AddressToIP(string address) =>
        IPAddress.TryParse(address, out IPAddress? parsed) ? NetworkAddress.Normalize(parsed) : IPAddress.None;

    internal static int CompareAddresses(IPAddress first, IPAddress second)
    {
        int family = first.AddressFamily.CompareTo(second.AddressFamily);
        return family != 0 ? family : first.GetAddressBytes().AsSpan().SequenceCompareTo(second.GetAddressBytes());
    }

    public static void Create() => Instance = new LoginManager();

    public static void Destroy() => Instance.Cleanup();
}
