using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Liberty.Files.Ini;
using Liberty.Files.Text;

namespace Liberty.Client;
using static Liberty.Client.LoginMgr_cpp;

public partial class CLoginMgr
{
    public CLoginMgr()
    {
        logins.Load();
    }

    protected override void Destruct()
    {
        Reset();
        characters.Delete();
        base.Destruct();
    }

    public void Reset()
    {
        ResetServerLists();
        loginAnswered = false;
        charactersAnswered = false;
        characterAnswered = false;
        characterVerified = false;
    }

    public void SaveLogin()
    {
        logins.current = server.id;
        logins.SetAccount(accountName);
        logins.SetTime((int)global::System.DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        logins.Save();
    }

    public string GetAccountName()
    {
        return accountName;
    }

    public bool HasLogin(ServerInfo? info)
    {
        return logins.Has(info!.id);
    }

    public int GetLoginTime(ServerInfo? info)
    {
        return logins.GetTime(info!.id);
    }

    public int JoinServer(bool logoutFirst)
    {
        if (logoutFirst && connected)
        {
            Logout();
        }
        connected = false;

        string address;
        if (SinglePlayer())
        {
            GameLog.Notice("Lancer/LoginMgr.cpp(266) : NOTICE:General:Starting single player game.\n");
            SetLocalServer();
            address = "localpass";
        }
        else
        {
            GameLog.Notice($"Lancer/LoginMgr.cpp(272) : NOTICE:General:MP Connect: Server {server.name}, IP {server.address}\n");
            address = $"tcpip, {server.address}:";
            if (server.port == 0)
            {
                address += string.Join(",", server.ports);
            }
            else
            {
                address += server.port.ToString(CultureInfo.InvariantCulture);
            }
        }

        string? passwordText = null;
        if (serverPassword.Length != 0)
        {
            passwordText = serverPassword;
        }
        Globals.g_pServer!.Connect(address, passwordText);
        return WaitForAnswer(ref connected, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
    }

    public void OnConnected(uint client)
    {
        clientID = client;
        connected = true;
    }

    public bool SetServer(ServerInfo? info)
    {
        if (!IsServerValid(info))
        {
            return false;
        }
        server.CopyFrom(info!);
        return true;
    }

    public void SetLocalServer()
    {
        if (connected)
        {
            return;
        }

        server.address = "localpass";
        server.ip = 0xFFFFFFFF;
        server.valid = true;
        server.ping = 0;
        server.players = 0;
        server.maxPlayers = 1;
        server.version = clientVersion;
        server.name = "";
        server.description = "";
        ResetServerLists();
    }

    public void Logout()
    {
        if (clientID != 0)
        {
            Globals.g_pServer!.DisConnect(clientID);
            serverConnectionLost = false;
            serverConnected = false;
            connected = false;
            loginAnswered = false;
            charactersAnswered = false;
            characters.free();
            characterAnswered = false;
            characterVerified = false;
        }
    }

    public int Login()
    {
        if (!connected)
        {
            return ANSWER_NONE;
        }

        SLoginInfo info = new SLoginInfo();
        loginAnswered = false;
        info.newAccount = newPlayer;
        info.account = FieldText(accountName, SLoginInfo.ACCOUNT_CHARS);
        Globals.g_pServer!.Login(info, clientID);

        int result = WaitForAnswer(ref loginAnswered, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
        if (result != ANSWER_RECEIVED)
        {
            return result;
        }
        if (loginResponse != LoginMgr_h.LOGIN_ACCEPTED)
        {
            return ANSWER_NONE;
        }

        if (!SinglePlayer())
        {
            SaveLogin();
        }
        else if (Globals.g_pServer != null)
        {
            if (commandLineG)
            {
                Globals.g_pServer.ReqDifficultyScale(0.0f, clientID);
            }
            else
            {
                Globals.g_pServer.ReqDifficultyScale(PerfOptions.GetEnumOption(PerfOptions.EnumOptionType.DIFFICULTY_SCALE), clientID);
            }
        }
        return result;
    }

    public void OnLoginResponse(FLPACKET_LOGINRESPONSE info)
    {
        loginResponse = info.result;
        loginAnswered = true;
    }

    public int RequestCharacters()
    {
        if (Globals.g_pServer == null)
        {
            return ANSWER_NONE;
        }

        charactersAnswered = false;
        characters.free();
        Globals.g_pServer.CharacterInfoReq(clientID, false);
        return WaitForAnswer(ref charactersAnswered, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
    }

    public int CreateNewCharacter(SCreateCharacterInfo info)
    {
        if (Globals.g_pServer == null)
        {
            return ANSWER_NONE;
        }

        charactersAnswered = false;
        characters.free();
        Globals.g_pServer.CreateNewCharacter(info, clientID);

        int result = WaitForAnswer(ref charactersAnswered, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
        if (charactersAnswered && characters.get_head() == null)
        {
            result = RequestCharacters();
            if (result == ANSWER_RECEIVED)
            {
                result = CREATE_NAME_TAKEN;
            }
        }
        return result;
    }

    public int DestroyCharacter(in CHARACTER_ID id)
    {
        if (Globals.g_pServer == null)
        {
            return ANSWER_NONE;
        }

        charactersAnswered = false;
        characters.free();
        Globals.g_pServer.DestroyCharacter(id, clientID);
        return WaitForAnswer(ref charactersAnswered, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
    }

    public void OnCharacterInfo(FLPACKET_CHARACTERINFO info)
    {
        charactersAnswered = true;

        MetaNode<CCharacterSet.CharacterInfo>? node = null;
        while (info.characters.traverse(ref node))
        {
            CCharacterSet.CharacterInfo character = new CCharacterSet.CharacterInfo();
            character.CopyFrom(node!.data!);
            characters.append(character);
        }

        failedSaves = info.failedSaves;
    }

    public CCharacterSet.CharacterInfo? GetCharacter(int index)
    {
        MetaNode<CCharacterSet.CharacterInfo>? node = null;
        for (int i = 0; characters.traverse(ref node); i++)
        {
            if (i == index)
            {
                return node!.data;
            }
        }
        return null;
    }

    public CCharacterSet.CharacterInfo? FindCharacter(in CHARACTER_ID id)
    {
        MetaNode<CCharacterSet.CharacterInfo>? node = null;
        while (characters.traverse(ref node))
        {
            if (node!.data!.id == id)
            {
                return node.data;
            }
        }
        return null;
    }

    public CCharacterSet.CharacterInfo? FindCharacter(string? name)
    {
        MetaNode<CCharacterSet.CharacterInfo>? node = null;
        while (characters.traverse(ref node))
        {
            if (node!.data!.name == name)
            {
                return node.data;
            }
        }
        return null;
    }

    public CCharacterSet.CharacterInfo? GetNewGameCharacter()
    {
        MetaNode<CCharacterSet.CharacterInfo>? node = null;
        while (characters.traverse(ref node))
        {
            if (node!.data!.isRestart)
            {
                return node.data;
            }
        }
        return null;
    }

    public CCharacterSet.CharacterInfo? GetAutosaveCharacter()
    {
        MetaNode<CCharacterSet.CharacterInfo>? node = null;
        while (characters.traverse(ref node))
        {
            if (node!.data!.isAutoSave)
            {
                return node.data;
            }
        }
        return null;
    }

    public void LoadNewCharacters()
    {
        newCharacters.Clear();
        NewChar.TheDB!.enumerate_factions(AddFaction, newCharacters);
    }

    public List<NewChar.Faction> GetNewCharacters()
    {
        return newCharacters;
    }

    public bool SelectNamedCharacter()
    {
        CCharacterSet.CharacterInfo? found = null;
        MetaNode<CCharacterSet.CharacterInfo>? node = null;
        while (characters.traverse(ref node))
        {
            CCharacterSet.CharacterInfo character = node!.data!;
            string name = character.name;
            if (!SinglePlayer())
            {
                if (AsciiLowerCaseComparer.Instance.Equals(name, characterName))
                {
                    found = character;
                    break;
                }
            }
            else if (string.Equals(characterName, "AutoSave", StringComparison.OrdinalIgnoreCase))
            {
                if (character.isAutoSave)
                {
                    found = character;
                    break;
                }
            }
            else if (AsciiLowerCaseComparer.Instance.Equals(name, characterName))
            {
                if (found == null || (found.isAutoSave && !character.isAutoSave))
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

    public bool SelectCharacter(in CHARACTER_ID id)
    {
        return SelectCharacter(FindCharacter(id));
    }

    public bool SelectCharacter(CCharacterSet.CharacterInfo? character)
    {
        if (character == null)
        {
            return false;
        }

        characterAnswered = false;
        characterVerified = false;
        Globals.g_pServer!.CharacterSelect(character.id, clientID);
        WaitForAnswer(ref characterAnswered, ANSWER_NOTICE_TIME, ANSWER_TIMEOUT);
        if (!characterVerified)
        {
            return false;
        }

        Player_SetVoice(character.voice);
        Player_SetHullStatus(character.hullStatus);
        Player_SetShipArch(character.shipArch);
        Player_SetCollisionGroups(character.collisionGroups);
        Player_SetEquipment(character.equipment);
        Player_SetCash((int)character.money, true);
        Player_SetCommCostume(character.costume);
        if (!IsNullID(character.@base))
        {
            Player_SetSystem(0);
            Player_SetBase(character.@base);
        }
        else
        {
            Player_SetBase(0);
            Player_SetSystem(character.system);
        }
        Player_SetLocation(character.room);
        playerName = character.name.Length < 24 ? character.name : character.name[..23];
        return true;
    }

    public void OnCharacterSelectVerified(FLPACKET_CHARSELECTVERIFIED info)
    {
        characterAnswered = true;
        if (!info.accepted)
        {
            return;
        }
        characterVerified = true;
        Player_SetReputation((int)info.vibe);
        if (!SinglePlayer())
        {
            Reputation.Vibe.SetClientID((int)info.vibe, clientID);
        }
    }

    public void SetCharacterName(string? name)
    {
        characterName = name is { Length: > 23 } ? name[..23] : name!;
    }

    public void ResetServerLists()
    {
        CancelEnums();
        servers.Clear();
        enumerations.Clear();
        enumerationQueue.Clear();
        enumerationCount = 0;

        foreach (ServerInfo info in addressServers)
        {
            info.enumerating = false;
            enumerations.Add(info.Clone());
        }
    }

    public ServerInfo? FindServer(uint id)
    {
        foreach (ServerInfo info in servers)
        {
            if (info.id == id)
            {
                return info;
            }
        }
        return null;
    }

    public ServerInfo? FindServer(string key, uint id)
    {
        foreach (ServerInfo info in servers)
        {
            if (info.key == key && info.id == id)
            {
                return info;
            }
        }
        return null;
    }

    public void SetApplicationGUID(ref global::System.Guid guid)
    {
        SetGUID(guid);
    }

    private void AddServer(ServerInfo info)
    {
        if (!IsServerValid(info))
        {
            return;
        }
        foreach (ServerInfo other in servers)
        {
            if (other.id == info.id && other.key == info.key)
            {
                return;
            }
        }
        servers.Add(info.Clone());
        listsChanged = true;
    }

    private void DropQueuedEnumeration(ServerInfo? info)
    {
        int index = enumerationQueue.FindIndex(queued => SameServer(queued, info!));
        if (index != -1)
        {
            enumerationQueue.RemoveAt(index);
        }
    }

    private void EndEnumeration(ServerInfo? info)
    {
        int index = enumerations.FindIndex(enumeration => enumeration.enumerating && SameServer(enumeration, info!));
        if (index != -1)
        {
            enumerations.RemoveAt(index);
            enumerationCount--;
        }
    }

    private void UpdateEnumerations()
    {
        if (enumerateLan && !IsEnumeratingHosts())
        {
            EnumerateHosts();
        }

        long now = Environment.TickCount64;

        servers.RemoveAll(server =>
        {
            long elapsed = now - server.enumTime;
            if (!server.lan || elapsed <= 5000)
            {
                return false;
            }
            server.ping = ServerInfo.PING_NO_ANSWER;
            listsChanged = true;
            return elapsed > 30000;
        });

        enumerations.RemoveAll(enumeration =>
        {
            if (!enumeration.enumerating || now - enumeration.enumTime < 1000)
            {
                return false;
            }

            if (enumeration.enumCount < MAX_ENUMERATION_TRIES)
            {
                enumeration.enumerating = false;
                enumerationQueue.Add(enumeration.Clone());
            }
            else
            {
                ServerInfo? known = enumeration.key.Length != 0 ? FindServer(enumeration.key, enumeration.id) : null;
                if (known != null)
                {
                    known.ping = ServerInfo.PING_NO_ANSWER;
                    listsChanged = true;
                }
            }
            enumerationCount--;
            return true;
        });

        if (enumerationCount >= MAX_ENUMERATIONS)
        {
            return;
        }

        if (enumerations.Count == 0 && enumerationQueue.Count != 0)
        {
            foreach (ServerInfo queued in enumerationQueue)
            {
                queued.enumerating = false;
                enumerations.Add(queued.Clone());
                ServerInfo? known = queued.key.Length != 0 ? FindServer(queued.key, queued.id) : null;
                if (known != null)
                {
                    known.ping = ServerInfo.PING_NOT_ASKED;
                    listsChanged = true;
                }
            }
            enumerationQueue.Clear();
        }

        foreach (ServerInfo next in enumerations)
        {
            if (next.enumerating)
            {
                continue;
            }

            bool enumerated = false;
            foreach (uint port in next.ports)
            {
                if (EnumerateHost(next.address, (ushort)port, 2))
                {
                    enumerated = true;
                }
            }
            if (enumerated)
            {
                enumerationCount++;
                next.enumerating = true;
            }
            next.enumTime = Environment.TickCount64;
            next.enumCount++;
            if (enumerationCount >= MAX_ENUMERATIONS)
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

            ServerInfo info = new ServerInfo();
            info.address = host;
            info.ip = AddressToIP(host);
            info.ports.Add((uint)port);
            addressServers.Add(info);
        }
    }

    public bool UpdateServerLists()
    {
        DispatchMsgs();
        UpdateEnumerations();

        if (listsChanged && Environment.TickCount64 - lastListChange >= 1000)
        {
            listsChanged = false;
            lastListChange = Environment.TickCount64;
            return true;
        }
        return false;
    }

    public void GetServerList(List<ServerInfo?> list, global::System.Func<ServerInfo?, ServerInfo?, bool> compare, IServerFilter filter)
    {
        list.Clear();
        foreach (ServerInfo info in servers)
        {
            if (filter.matches(info))
            {
                list.Add(info);
            }
        }

        list.SortAsVisualCpp(compare);
    }

    public override void OnAddHost(global::Liberty.Network.HostAnswer host)
    {
        ServerInfo info = new ServerInfo();
        info.valid = true;
        info.ping = host.RoundTrip;
        info.players = host.Players;
        info.maxPlayers = host.MaxPlayers;
        info.enumTime = Environment.TickCount64;
        info.version = 0;
        info.lan = host.Lan;
        info.name = host.Name;
        info.address = host.Address;
        info.ip = AddressToIP(info.address);

        if (info.ip == 0xFFFFFFFF)
        {
            return;
        }

        info.port = host.Port;
        info.password = host.Password;

        if (host.Response.Length != 0)
        {
            byte[] response = new byte[host.Response.Length + 2 + 1];
            host.Response.CopyTo(response, 0);
            string? answer = global::System.Text.Encoding.Latin1.GetString(response);

            string? pvpField = NextField(ref answer);
            if (pvpField == null)
            {
                return;
            }
            info.allowPvp = LeadingNumber.Integer(pvpField) != 0;

            string? newPlayersField = NextField(ref answer);
            if (newPlayersField == null)
            {
                return;
            }
            info.allowNewPlayers = LeadingNumber.Integer(newPlayersField) != 0;

            string? version = NextField(ref answer);
            if (version == null)
            {
                return;
            }
            info.version = (uint)LeadingNumber.Integer(version);

            string? id = NextField(ref answer);
            if (id == null)
            {
                return;
            }
            info.id = (uint)CNumbers.LegacyAtoi(global::System.Text.Encoding.Latin1.GetBytes(id));

            string? key = NextField(ref answer);
            if (key == null)
            {
                return;
            }
            info.key = key;
            byte[] rest = global::System.Text.Encoding.Latin1.GetBytes(answer!);
            info.description = Text.BeforeNul(Text.FromUtf16(rest));
        }

        if (info.id == 0xFFFFFFFF)
        {
            return;
        }

        EndEnumeration(info);
        DropQueuedEnumeration(info);

        ServerInfo? known = FindServer(info.key, info.id);
        if (known == null)
        {
            AddServer(info);
            return;
        }

        known.allowPvp = info.allowPvp;
        known.allowNewPlayers = info.allowNewPlayers;
        known.password = info.password;
        known.description = info.description;
        known.name = info.name;
        known.players = info.players;
        known.maxPlayers = info.maxPlayers;
        known.ping = info.ping < known.ping ? info.ping : known.ping;
        known.enumTime = info.enumTime;
        known.version = info.version;
        known.lan = info.lan;
        listsChanged = true;
        known.enumerating = false;
    }
}

public static partial class Globals
{
    public static int WaitForAnswer(ref bool answered, float noticeTime, float timeout)
    {
        int result = ANSWER_RECEIVED;
        connectErrorCode = 0;
        double start = Timing.read();

        if (!SinglePlayer())
        {
            NN_GeneralDialogs_OpenBlocking();
        }
        while (!answered && !serverConnectionLost && connectErrorCode == 0 && Globals.g_pServer != null)
        {
            Globals.g_pServer.Update();
            if (Timing.read() - start > (SinglePlayer() ? timeout : noticeTime))
            {
                break;
            }
        }
        if (!SinglePlayer())
        {
            NN_GeneralDialogs_CloseBlocking();
        }

        if (!SinglePlayer() && !answered && !serverConnectionLost && connectErrorCode == 0)
        {
            NN_GeneralDialogs_OpenNetworkOperation(0x736);
            while (!answered && !serverConnectionLost && connectErrorCode == 0)
            {
                int exitCode = 0;
                if (!NN_GeneralDialogs_IsNetworkOperationOpen() || !Main_PumpMessages(ref exitCode))
                {
                    result = ANSWER_CANCELLED;
                    break;
                }
                if (Globals.g_pServer == null)
                {
                    result = ANSWER_NONE;
                    break;
                }
                Globals.g_pServer.Update();
                if (Timing.read() - start > timeout)
                {
                    result = ANSWER_NONE;
                    break;
                }
                Win3D_Update(Timing_GetDelta());
                if (RenderMgr_BeginScene())
                {
                    Win3D_Draw();
                    RenderMgr_EndScene();
                    RenderMgr_SwapBuffers();
                }
            }
            NN_GeneralDialogs_CloseNetworkOperation();
        }

        if (serverConnectionLost)
        {
            result = ANSWER_NONE;
        }
        if (connectErrorCode != 0)
        {
            if (connectErrorCode == (int)global::Liberty.Network.ConnectResult.InvalidPassword)
            {
                result = ANSWER_INVALID_PASSWORD;
            }
            else if (connectErrorCode == (int)global::Liberty.Network.ConnectResult.SessionFull)
            {
                result = ANSWER_SESSION_FULL;
            }
            else
            {
                result = ANSWER_CONNECT_FAILED;
            }
        }
        else if (result == ANSWER_CANCELLED && !SinglePlayer() && !Intro_InServerSelect())
        {
            ListServer_Disconnect();
            Intro_SetReturnMode(INTRO_RETURN_SERVER_LIST);
            KeyMap_SendEvent(USER_EXIT_GAME, false);
        }
        return result;
    }

    public static bool IsServerValid(ServerInfo? server)
    {
        return server!.valid;
    }
}

internal static partial class LoginMgr_cpp
{
    internal const uint MAX_ENUMERATIONS = 5;
    internal const uint MAX_ENUMERATION_TRIES = 5;
    internal static long lastListChange = 0;

    internal static string? NextField(ref string? text)
    {
        int terminator = text!.IndexOf('\0');
        int end = (terminator < 0 ? text : text.Substring(0, terminator)).IndexOf(':');
        if (end == -1)
        {
            return null;
        }
        string fieldText = text.Substring(0, end);
        text = text.Substring(end + 1);
        return fieldText;
    }

    internal static bool SameServer(ServerInfo a, ServerInfo b)
    {
        return (a.key.Length != 0 && a.key == b.key && a.id == b.id) ||
            (a.port != 0 && a.address == b.address && a.port == b.port);
    }

    internal static uint AddressToIP(string address)
    {
        return IPAddress.TryParse(address, out IPAddress? ip) && ip.AddressFamily == AddressFamily.InterNetwork
            ? BinaryPrimitives.ReadUInt32BigEndian(ip.GetAddressBytes())
            : 0xFFFFFFFF;
    }

    internal static bool AddFaction(uint id, NewChar.Faction? faction, object? context)
    {
        ((List<NewChar.Faction>)context!).Add(faction!);
        return true;
    }
}
