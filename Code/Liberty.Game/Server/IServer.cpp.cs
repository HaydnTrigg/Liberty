
namespace Liberty.Game.Server;
using static Liberty.Game.Server.IServer_cpp;

public partial class IServerImpl
{
    public override bool Startup(SStartupInfo info)
    {
        startTime = 0.0;
        gameClock.start();
        CRuntime.srand(CRuntime.GetTickCount());

        RefreshLoadingProgress();
        if (CreateID(GAME_NAME) == 0)
        {
            return false;
        }
        Players.init((uint)info.maxPlayers, info.allowNewPlayers, info.multipleCharacters);

        RefreshLoadingProgress();
        LoadClient(info.clientDll);
        pClient = GetClient();
        pChatClient = GetChatClient();
        if (pClient == null)
        {
            SERVER_ERROR("Server/IServer.cpp", 219, "cannot load the client interface '%s'\n", info.clientDll);
            return false;
        }

        RefreshLoadingProgress();
        serverStats.Zero();

        bool result = DataConfig.startup(info.iniPath, null, null) == 0;
        if (result)
        {
            ReadInitialWorld(info.iniPath);
            LoadControllers(info.iniPath);

            RefreshLoadingProgress();
            if (!SinglePlayer())
            {
                LoadInitialWorld();
            }

            RefreshLoadingProgress();
            StartupBases((uint)info.maxPlayers);

            RefreshLoadingProgress();
            StartupSpace((uint)info.maxPlayers, info.allowPvp);

            RefreshLoadingProgress();
        }

        bool started = pClient.Startup((uint)info.maxPlayers, (uint)info.port);

        RefreshLoadingProgress();
        return result && started;
    }

    public override void Shutdown()
    {
        Players.logout_all();

        ShutdownSpace();
        CObject.ReleaseAll();
        ShutdownBases();
        ShutdownControllers();
        DataConfig.shutdown();

        if (pClient != null)
        {
            pClient.Shutdown();
            FreeClient(pClient);
            pClient = null;
        }

        Players.free();
    }

    public override int Update()
    {
        pClient!.DispatchMsgs();
        return 1;
    }

    public override void ElapseTime(float seconds)
    {
        double delta = gameClock.read_dt();
        if (delta < 0.0)
        {
            delta = 0.0;
        }
        elapsedTime += delta;

        UpdateSpace(seconds);
        UpdateBases(seconds);
        UpdateControllers(seconds);
        UpdateTimers(seconds);
    }

    public override void SetActiveConnection(EFLConnection arg0)
    {
    }

    public override bool SwapConnections(EFLConnection arg0, EFLConnection arg1)
    {
        return true;
    }

    public override void Connect(string? arg0, ref string arg1)
    {
    }

    public virtual void PushToServer(CDAPacket? arg0)
    {
    }

    public override void DisConnect(uint client, EFLConnection arg1)
    {
        if (!Players.is_valid(client))
        {
            return;
        }

        if ((Players[client].location & 0x3FFFFFFF) != 0)
        {
            Globals.Server.LocationInfoRequest(Players[client].location, client, false);
            Globals.Server.LocationExit(Players[client].location, client);
        }
        if ((Players[client].@base & 0x3FFFFFFF) != 0)
        {
            Globals.Server.BaseInfoRequest(Players[client].@base, client, false);
            Globals.Server.BaseExit(Players[client].@base, client);
        }

        Players.logout(client);
    }

    public override void OnConnect(uint client)
    {
        pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE(client, Players.GetMOTD());
    }

    public override void Login(SLoginInfo info, uint client)
    {
        if (!SinglePlayer() && Players[client].client != 0)
        {
            return;
        }

        FLPACKET_LOGINRESPONSE response = new();
        response.unknown00 = Players.login(info, client);
        if (response.unknown00 == 3)
        {
            SendControllerMessage((int)CONTROLLER_MSG_LOGIN, client);
        }

        pClient!.Send_FLPACKET_SERVER_LOGINRESPONSE(client, response);

        if (response.unknown00 == 3)
        {
            serverStats.logins++;
        }
        else
        {
            serverStats.failedLogins++;
        }
    }

    public override void CharacterInfoReq(uint client, bool none)
    {
        if (!Players.is_valid(client))
        {
            return;
        }

        FLPACKET_CHARACTERINFO info = new();
        if (!none)
        {
            Players[client].get_character_list(info);
        }
        pClient!.Send_FLPACKET_SERVER_CHARACTERINFO(client, info);
    }

    public override void NewCharacterInfoReq(uint arg0)
    {
    }

    public override void CharacterSkipAutosave(uint client)
    {
        if (Players.is_valid(client))
        {
            Players[client].set_skip_autosave();
        }
    }

    public override uint GetServerID()
    {
        return Players.GetServerID();
    }

    public override string? GetServerSig()
    {
        return Players.GetServerSig();
    }

    public override void CharacterSelect(in CHARACTER_ID id, uint client)
    {
        if (!Players.is_valid(client))
        {
            return;
        }
        if (!Players[client].select_character(id, client))
        {
            FLPACKET_CHARSELECTVERIFIED refused = new();
            pClient!.Send_FLPACKET_SERVER_CHARSELECTVERIFIED(client, refused);
            return;
        }

        FLPACKET_SETREPUTATION info = new();
        info.vibe = Players[client].get_reputation();
        info.relations = new FLPACKET_REPRELATION[Reputation.group_count()];

        Reputation.Relation[] relations = new Reputation.Relation[info.relations.Length];
        string? name = null;
        Reputation.Vibe.Get(info.vibe, ref info.affiliation, ref info.rank, ref info.relationCount,
            relations, info.firstName, info.secondName, ref name);
        for (int i = 0; i < relations.Length; i++)
        {
            info.relations[i].group = relations[i].group;
            info.relations[i].feeling = relations[i].feelings;
        }
        if (name == null)
        {
            info.name[0] = 0;
        }
        else
        {
            for (int i = 0; i < name.Length; i++)
            {
                info.name[i] = name[i];
            }
            info.name[name.Length] = 0;
        }

        for (PlayerData? player = Players.traverse_active(null); player != null; player = Players.traverse_active(player))
        {
            pClient!.Send_FLPACKET_SERVER_SETREPUTATION(player.get_client_id(), info);
        }

        SystemEnterMessage selected = new();
        selected.system = Players[client].system;
        selected.client = client;
        SendControllerMessage((int)CONTROLLER_MSG_CHARACTER_SELECTED, selected);

        FLPACKET_CHARSELECTVERIFIED verified = new();
        verified.unknown00 = (uint)info.vibe;
        verified.unknown08 = Globals.GetGameTime();
        verified.accepted = true;
        pClient!.Send_FLPACKET_SERVER_CHARSELECTVERIFIED(client, verified);

        uint affiliation = unchecked((uint)(-1));
        int vibe = Players[client].get_reputation();
        Reputation.Vibe.GetAffiliation(vibe, ref affiliation, false);
        pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_2(client, Players[client].ship, affiliation);

    }

    public override void CreateNewCharacter(in SCreateCharacterInfo info, uint client)
    {
        bool created = Players.create_new_character(info, client);
        CharacterInfoReq(client, !created);
    }

    public override void DestroyCharacter(in CHARACTER_ID id, uint client)
    {
        if (Players.is_valid(client))
        {
            Players[client].destroy_character(id, client);
            CharacterInfoReq(client, false);
        }
    }

    public override void GFObjSelect(uint @object, uint client)
    {
        if ((Players[client].@base & 0x3FFFFFFF) == 0 || Universe.get_base(Players[client].@base) == null)
        {
            return;
        }

        ControllerArgs args = new();
        args.id = @object;
        args.client = client;
        SendControllerMessage((int)CONTROLLER_MSG_GF_OBJ_SELECTED, args);
    }

    public override void MissionResponse(uint arg1, uint arg2, bool accept, uint client)
    {
        MissionResponseMessage args = new();
        args.id = arg1;
        args.type = arg2;
        args.accepted = accept;
        args.client = client;
        SendControllerMessage((int)CONTROLLER_MSG_MISSION_RESPONSE, args);
    }

    public override void InterfaceItemUsed(uint arg1, uint arg2)
    {
        ControllerArgPair args = default;
        args.arg1 = arg1;
        args.arg2 = arg2;
        SendControllerMessage((int)CONTROLLER_MSG_INTERFACE_ITEM_USED, args);
    }

    public override void RTCDone(uint arg1, uint arg2)
    {
        ControllerArgPair args = default;
        args.arg1 = arg1;
        args.arg2 = arg2;
        SendControllerMessage((int)CONTROLLER_MSG_RTC_DONE, args);
    }

    public override void AbortMission(uint client, uint arg2)
    {
        ControllerArgPair args = default;
        args.arg1 = client;
        args.arg2 = arg2;
        SendControllerMessage((int)CONTROLLER_MSG_ABORT_MISSION, args);

        serverStats.abortedMissions++;
    }

    public override void SaveGame(in CHARACTER_ID id, string? description, uint client)
    {
        if (SinglePlayer() && Players.is_valid(client) && (Players[client].ship & 0x3FFFFFFF) == 0)
        {
            Players[client].save_game(id, description, 0);
        }
    }

    public override void MissionSaveB(uint client, uint slot)
    {
        if (SinglePlayer() && Players.is_valid(client))
        {
            Players[client].save(slot);
        }
    }

    public override void ReqDifficultyScale(float scale, uint client)
    {
        if (SinglePlayer() && Players.is_valid(client))
        {
            Players[client].set_difficulty_scale(scale);
        }
    }

    public void GetServerStats(ServerStats stats)
    {
        stats.CopyFrom(serverStats);

        uint count = 0;
        for (PlayerData? player = Players.traverse_active(null); player != null; player = Players.traverse_active(player))
        {
            count++;
        }
        stats.unknown28 = 0;
        stats.unknown24 = 0;
        stats.unknown20 = 0;
        stats.players = count;
    }
}

public static partial class Globals
{
    public static double GetGameTime()
    {
        return startTime + elapsedTime;
    }

    public static void SaveGameTime(ISave? save)
    {
        save!.write_header("Time");
        save.write_float("seconds", (float)GetGameTime());
        Reputation.Save(save);
        SendControllerMessage((int)CONTROLLER_MSG_SAVE_GAME, save.get_handle());
    }

    public static void LoadGameTime(INI_Reader ini)
    {
        INI_Reader.State state = new();
        ini.get_state(state);
        double seconds = 0.0;
        while (ini.read_header())
        {
            if (ini.is_header("Time"))
            {
                ini.read_value();
                seconds = ini.get_value_float(0);
                break;
            }
        }
        ini.set_state(state);

        startTime = seconds;
        gameClock.start();

        Reputation.FreeFeelings();
        Reputation.LoadFeelings(ini);

        SendControllerMessage((int)CONTROLLER_MSG_LOAD_GAME, ini);
    }

    public static void AllocReputationID(ref int id)
    {
        uint i = lastReputationID + 1;
        if (i >= REPUTATION_ID_COUNT)
        {
            i = 0;
        }

        bool searching = true;
        while (reputationIDs[(int)i])
        {
            if (!searching)
            {
                break;
            }
            if (++i >= REPUTATION_ID_COUNT)
            {
                i = 0;
            }
            if (i == lastReputationID)
            {
                searching = false;
            }
        }

        if (!searching)
        {
            id = -1;
            return;
        }
        reputationIDs[(int)i] = true;
        lastReputationID = i;
        id = (int)i;
    }

    public static void FreeReputationID(int id)
    {
        if (id >= 0 && (uint)id < REPUTATION_ID_COUNT)
        {
            reputationIDs[id] = false;
        }
    }

    public static IServer? GetServerInterface()
    {
        return Globals.Server;
    }

    public static IChatServer? GetChatServerInterface()
    {
        return Globals.Server;
    }
}

internal static partial class IServer_cpp
{
    internal const string GAME_NAME = "Liberty";
    internal static Timing.Delta gameClock = new();
    internal static double startTime = 0.0;
    internal static double elapsedTime = 0.0;
    internal const uint REPUTATION_ID_COUNT = 4096;
    internal static global::System.Collections.BitArray reputationIDs = new((int)REPUTATION_ID_COUNT);
    internal static uint lastReputationID = 0;

    internal static void ReadInitialWorld(string? ini_file)
    {
        using INI_Reader ini = new();
        if (!ini.open(ini_file, false))
        {
            return;
        }

        bool found = false;
        while (!found && ini.read_header())
        {
            if (!ini.is_header(GAME_NAME))
            {
                continue;
            }
            while (!found && ini.read_value())
            {
                if (ini.is_value("initial_world"))
                {
                    string world = initialWorld;
                    CopyTruncated(ref world, CRuntime.MAX_PATH, ini.get_value_string());
                    initialWorld = world;
                    found = true;
                }
            }
        }
    }

    internal static void LoadInitialWorld()
    {
        string directory;
        string path;
        directory = Text.Fit(DALib.Data!.GetFileName(), CRuntime.MAX_PATH - 1);
        path = CRuntime._makepath(null, directory, initialWorld, null);

        using INI_Reader ini = new();
        ini.open(path, false);
        LoadGameTime(ini);
    }
}
