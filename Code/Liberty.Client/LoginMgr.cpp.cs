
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

    public bool SaveLogin()
    {
        logins.Get(server.id);
        logins.current = server.id;
        logins.SetAccount(accountName);
        logins.SetTime((int)global::System.DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        return logins.Save();
    }

    public string GetAccountName()
    {
        return accountName;
    }

    public string GetPassword()
    {
        return password;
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
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Lancer/LoginMgr.cpp", 266,
                "Starting single player game.\n");
            SetLocalServer();
            address = "localpass";
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Lancer/LoginMgr.cpp", 272,
                CFormat.Sprintf("MP Connect: Server %S, IP %S\n", server.name, server.address));
            address = CFormat.Sprintf("tcpip, %S:", server.address);
            if (server.port == 0)
            {
                for (int i = 0; i < server.ports.size(); i++)
                {
                    if (i > 0)
                    {
                        address += ",";
                    }
                    address += CFormat.Sprintf("%u", (uint)server.ports[i]);
                }
            }
            else
            {
                address += CFormat.Sprintf("%u", server.port);
            }
        }

        string? passwordText = null;
        if (serverPassword.Length != 0)
        {
            passwordText = serverPassword;
        }
        Globals.g_pServer!.Connect(address, ref passwordText);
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

    public bool SetLocalServer()
    {
        if (connected)
        {
            return false;
        }

        server.address = "localpass";
        server.ip = 0xFFFFFFFF;
        server.unknown28 = 1;
        server.ping = 0;
        server.players = 0;
        server.maxPlayers = 1;
        server.unknown98 = 2;
        server.version = clientVersion;
        server.name = "";
        server.description = "";
        server.unknown74 = "";
        ResetServerLists();
        return true;
    }

    public bool Logout()
    {
        if (clientID != 0)
        {
            Globals.g_pServer!.DisConnect(clientID, (EFLConnection)0);
            serverConnectionLost = false;
            serverConnected = false;
            connected = false;
            loginAnswered = false;
            charactersAnswered = false;
            characters.free();
            characterAnswered = false;
            characterVerified = false;
        }
        return true;
    }

    public int Login()
    {
        if (!connected)
        {
            return ANSWER_NONE;
        }

        SLoginInfo info = new SLoginInfo();
        loginAnswered = false;
        info.unknownC0 = newPlayer;
        for (int i = 0; i < 40; i++)
        {
            info.account[i] = CRuntime.CharAt(accountName, i);
        }
        for (int i = 0; i < 16; i++)
        {
            info.unknownA0[i] = CRuntime.CharAt(password, i);
        }
        info.account[39] = 0;
        info.unknownA0[15] = 0;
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

    public void OnLoginResponse(uint arg0, FLPACKET_LOGINRESPONSE info)
    {
        loginResponse = info.unknown00;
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

    public int CreateNewCharacter(in SCreateCharacterInfo info)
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

        failedSaves = info.unknown14;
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
            if (CRuntime.WcsCmp(node!.data!.name, name) == 0)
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
            if (node!.data!.unknown200)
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
            if (node!.data!.unknown201)
            {
                return node.data;
            }
        }
        return null;
    }

    public bool LoadNewCharacters()
    {
        newCharacters.clear();
        NewChar.TheDB!.enumerate_factions(AddFaction, newCharacters);
        return true;
    }

    public StdVector<NewChar.Faction> GetNewCharacters()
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
                if (CRuntime.WcsICmp(name, characterName) == 0)
                {
                    found = character;
                    break;
                }
            }
            else if (CRuntime.WcsICmp(characterName, "AutoSave") == 0)
            {
                if (character.unknown201)
                {
                    found = character;
                    break;
                }
            }
            else if (CRuntime.WcsICmp(name, characterName) == 0)
            {
                if (found == null || (found.unknown201 && !character.unknown201))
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

        Player_SetVoice(character.unknown26C);
        Player_SetHullStatus(character.unknown244);
        Player_SetShipArch(character.unknown230);
        Player_SetCollisionGroups(character.collisionGroups);
        Player_SetEquipment(character.equipment);
        Player_SetCash((int)character.unknown234, true);
        Player_SetBaseCostume(character.commCostume);
        Player_SetCommCostume(character.costume);
        if (!IsNullID(character.unknown264))
        {
            Player_SetSystem(0);
            Player_SetBase(character.unknown264);
        }
        else
        {
            Player_SetBase(0);
            Player_SetSystem(character.unknown260);
        }
        Player_SetLocation(character.unknown268);
        for (int i = 0; i < 24; i++)
        {
            playerName[i] = CRuntime.CharAt(character.name, i);
        }
        playerName[23] = 0;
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
        Player_SetReputation((int)info.unknown00);
        if (!SinglePlayer())
        {
            Reputation.Vibe.SetClientID((int)info.unknown00, clientID);
        }
        gameTime = info.unknown08;
    }

    public void SetCharacterName(string? name)
    {
        characterName = Text.Fit(name, 23);
    }

    public void ResetServerLists()
    {
        CancelEnums();
        servers.clear();
        enumerations.clear();
        enumerationQueue.clear();
        enumerationCount = 0;

        foreach (ServerInfo info in addressServers)
        {
            info.enumerating = false;
            enumerations.push_back(info.Clone());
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
        servers.push_back(info.Clone());
        listsChanged = true;
    }

    private void DropQueuedEnumeration(ServerInfo? info)
    {
        for (var it = enumerationQueue.begin(); it != enumerationQueue.end(); ++it)
        {
            if (SameServer(it.Value, info!))
            {
                enumerationQueue.erase(it);
                return;
            }
        }
    }

    private void EndEnumeration(ServerInfo? info)
    {
        for (var it = enumerations.begin(); it != enumerations.end(); ++it)
        {
            if (it.Value.enumerating && SameServer(it.Value, info!))
            {
                enumerations.erase(it);
                enumerationCount--;
                return;
            }
        }
    }

    private void UpdateEnumerations()
    {
        if (enumerateLan && !IsEnumeratingHosts())
        {
            EnumerateHosts();
        }

        uint now = CRuntime.GetTickCount();

        for (var it = servers.begin(); it != servers.end();)
        {
            uint elapsed = now - it.Value.enumTime;
            if (it.Value.lan && elapsed > 5000)
            {
                it.Value.ping = ServerInfo.PING_NO_ANSWER;
                listsChanged = true;
                if (elapsed > 30000)
                {
                    it = servers.erase(it);
                    continue;
                }
            }
            ++it;
        }

        for (var it = enumerations.begin(); it != enumerations.end();)
        {
            if (!it.Value.enumerating || now - it.Value.enumTime < 1000)
            {
                ++it;
                continue;
            }

            if (it.Value.enumCount < MAX_ENUMERATION_TRIES)
            {
                it.Value.enumerating = false;
                enumerationQueue.push_back(it.Value.Clone());
            }
            else
            {
                ServerInfo? known = it.Value.key.Length != 0 ? FindServer(it.Value.key, it.Value.id) : null;
                if (known != null)
                {
                    known.ping = ServerInfo.PING_NO_ANSWER;
                    listsChanged = true;
                }
            }
            it = enumerations.erase(it);
            enumerationCount--;
        }

        if (enumerationCount >= MAX_ENUMERATIONS)
        {
            return;
        }

        if (enumerations.empty() && !enumerationQueue.empty())
        {
            foreach (ServerInfo queued in enumerationQueue)
            {
                queued.enumerating = false;
                enumerations.push_back(queued.Clone());
                ServerInfo? known = queued.key.Length != 0 ? FindServer(queued.key, queued.id) : null;
                if (known != null)
                {
                    known.ping = ServerInfo.PING_NOT_ASKED;
                    listsChanged = true;
                }
            }
            enumerationQueue.clear();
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
            next.enumTime = CRuntime.GetTickCount();
            next.enumCount++;
            if (enumerationCount >= MAX_ENUMERATIONS)
            {
                return;
            }
        }
    }

    public bool AddServerAddress(string? address)
    {
        if (address == null)
        {
            return false;
        }

        string host = address;
        int colon = host.LastIndexOf(':');
        if (colon != -1)
        {
            int port = CRuntime.atoi(host.Substring(colon + 1));
            host = host.Substring(0, colon);

            string name = Text.Fit(host, 1023);

            ServerInfo info = new ServerInfo();
            info.address = name;
            info.ip = global::System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(CRuntime.inet_addr(host));
            info.ports.push_back((uint)port);
            addressServers.push_back(info);
        }
        return true;
    }

    public bool UpdateServerLists()
    {
        DispatchMsgs();
        UpdateEnumerations();

        if (listsChanged && CRuntime.GetTickCount() - lastListChange >= 1000)
        {
            listsChanged = false;
            lastListChange = CRuntime.GetTickCount();
            return true;
        }
        return false;
    }

    public void GetServerList(StdVector<ServerInfo?> list, global::System.Func<ServerInfo?, ServerInfo?, bool>? compare, IServerFilter? filter)
    {
        list.clear();
        list.reserve(servers.size());
        foreach (ServerInfo info in servers)
        {
            if (filter == null || filter.matches(info))
            {
                list.push_back(info);
            }
        }

        if (compare != null)
        {
            Std.sort(list.begin(), list.end(), compare);
        }
    }

    public override void OnAddHost(global::Liberty.Network.HostAnswer host)
    {
        ServerInfo info = new ServerInfo();
        info.unknown28 = 1;
        info.ping = host.RoundTrip;
        info.players = host.Players;
        info.maxPlayers = host.MaxPlayers;
        info.unknown98 = 2;
        info.enumTime = CRuntime.GetTickCount();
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
            string? data = global::System.Text.Encoding.Latin1.GetString(response);

            string? flag96 = NextField(ref data);
            if (flag96 == null)
            {
                return;
            }
            info.allowPvp = CRuntime.atoi(flag96) != 0;

            string? flag95 = NextField(ref data);
            if (flag95 == null)
            {
                return;
            }
            info.allowNewPlayers = CRuntime.atoi(flag95) != 0;

            string? version = NextField(ref data);
            if (version == null)
            {
                return;
            }
            info.version = (uint)CRuntime.atoi(version);

            string? id = NextField(ref data);
            if (id == null)
            {
                return;
            }
            info.id = (uint)CRuntime.LegacyAtoi(id);

            string? key = NextField(ref data);
            if (key == null)
            {
                return;
            }
            info.key = key;
            info.description = Text.FromWide(global::System.Runtime.InteropServices.MemoryMarshal.Cast<byte, char>(
                global::System.Text.Encoding.Latin1.GetBytes(data!)));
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
        known.answerCount++;
        known.ping = info.ping < known.ping ? info.ping : known.ping;
        known.unknown40 = 0;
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
        waitingForAnswer = true;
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
        waitingForAnswer = false;
        return result;
    }

    public static bool IsServerValid(ServerInfo? server)
    {
        return server!.unknown28 != 0 && server.unknown98 != 0;
    }
}

internal static partial class LoginMgr_cpp
{
    internal const uint MAX_ENUMERATIONS = 5;
    internal const uint MAX_ENUMERATION_TRIES = 5;
    internal static bool waitingForAnswer = false;
    internal static uint lastListChange = 0;

    internal static string? NextField(ref string? text)
    {
        int terminator = text!.IndexOf('\0');
        int end = (terminator < 0 ? text : text.Substring(0, terminator)).IndexOf(':');
        if (end == -1)
        {
            return null;
        }
        string field = text.Substring(0, end);
        text = text.Substring(end + 1);
        return field;
    }

    internal static bool SameServer(ServerInfo a, ServerInfo b)
    {
        return (a.key.Length != 0 && a.key == b.key && a.id == b.id) ||
            (a.port != 0 && a.address == b.address && a.port == b.port);
    }

    internal static uint AddressToIP(string address)
    {
        string text = CFormat.Sprintf("%S", address);
        return global::System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(CRuntime.inet_addr(text));
    }

    internal static bool AddFaction(uint id, NewChar.Faction? faction, object? context)
    {
        ((StdVector<NewChar.Faction>)context!).push_back(faction!);
        return true;
    }
}
