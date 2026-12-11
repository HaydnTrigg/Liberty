
namespace Liberty.Game.Server;
using static Liberty.Game.Server.IServer_cpp;

public partial class IServerImpl
{
    public override bool Startup(SStartupInfo info)
    {
        ServerModule.Current.startTime = 0.0;
        ServerModule.Current.gameClock.start();
        GameRandom.Seed(unchecked((int)global::System.Environment.TickCount64));

        RefreshLoadingProgress();
        if (CreateID(GAME_NAME) == 0)
        {
            return false;
        }
        ServerModule.Current.Players.init((uint)info.maxPlayers, info.allowNewPlayers, info.multipleCharacters);

        RefreshLoadingProgress();
        ServerModule.Current.pClient = info.client;
        ServerModule.Current.pChatClient = info.chatClient;
        if (ServerModule.Current.pClient == null)
        {
            SERVER_ERROR("Server/IServer.cpp", 219, "cannot load the client interface\n");
            return false;
        }

        RefreshLoadingProgress();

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
            StartupBases();

            RefreshLoadingProgress();
            StartupSpace(info.allowPvp);

            RefreshLoadingProgress();
        }

        bool started = ServerModule.Current.pClient.Startup((uint)info.maxPlayers, (uint)info.port);

        RefreshLoadingProgress();
        return result && started;
    }

    public override void Shutdown()
    {
        ServerModule.Current.Players.logout_all();

        ShutdownSpace();
        CObject.ReleaseAll();
        ShutdownBases();
        ShutdownControllers();
        DataConfig.shutdown();

        if (ServerModule.Current.pClient != null)
        {
            ServerModule.Current.pClient.Shutdown();
            ServerModule.Current.pClient = null;
        }

        ServerModule.Current.Players.free();
    }

    public override void Update()
    {
        ServerModule.Current.pClient!.DispatchMsgs();
    }

    public override void ElapseTime(float seconds)
    {
        double delta = ServerModule.Current.gameClock.read_dt();
        if (delta < 0.0)
        {
            delta = 0.0;
        }
        ServerModule.Current.elapsedTime += delta;

        UpdateSpace(seconds);
        UpdateBases();
        UpdateControllers(seconds);
        UpdateTimers(seconds);
    }

    public override void Connect(string? address, string? password)
    {
    }

    public override void DisConnect(uint client)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }

        if ((ServerModule.Current.Players[client].location & 0x3FFFFFFF) != 0)
        {
            ServerModule.Current.Server.LocationInfoRequest(ServerModule.Current.Players[client].location, client, false);
            ServerModule.Current.Server.LocationExit(ServerModule.Current.Players[client].location, client);
        }
        if ((ServerModule.Current.Players[client].@base & 0x3FFFFFFF) != 0)
        {
            ServerModule.Current.Server.BaseInfoRequest(ServerModule.Current.Players[client].@base, client, false);
            ServerModule.Current.Server.BaseExit(ServerModule.Current.Players[client].@base, client);
        }

        ServerModule.Current.Players.logout(client);
    }

    public override void OnConnect(uint client)
    {
        ServerModule.Current.pClient!.Send_FLPACKET_SERVER_MISCOBJUPDATE_MOTD(client, ServerModule.Current.Players.GetMOTD());
    }

    public override void Login(SLoginInfo info, uint client)
    {
        if (!SinglePlayer() && ServerModule.Current.Players[client].client != 0)
        {
            return;
        }

        FLPACKET_LOGINRESPONSE response = new();
        response.result = ServerModule.Current.Players.login(info, client);
        if (response.result == 3)
        {
            SendControllerMessage((int)CONTROLLER_MSG_LOGIN, client);
        }

        ServerModule.Current.pClient!.Send_FLPACKET_SERVER_LOGINRESPONSE(client, response);
    }

    public override void CharacterInfoReq(uint client, bool none)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }

        FLPACKET_CHARACTERINFO info = new();
        if (!none)
        {
            ServerModule.Current.Players[client].get_character_list(info);
        }
        ServerModule.Current.pClient!.Send_FLPACKET_SERVER_CHARACTERINFO(client, info);
    }

    public override void CharacterSkipAutosave(uint client)
    {
        if (ServerModule.Current.Players.is_valid(client))
        {
            ServerModule.Current.Players[client].set_skip_autosave();
        }
    }

    public override uint GetServerID()
    {
        return ServerModule.Current.Players.GetServerID();
    }

    public override string? GetServerSig()
    {
        return ServerModule.Current.Players.GetServerSig();
    }

    public override void CharacterSelect(in CHARACTER_ID id, uint client)
    {
        if (!ServerModule.Current.Players.is_valid(client))
        {
            return;
        }
        if (!ServerModule.Current.Players[client].select_character(id, client))
        {
            FLPACKET_CHARSELECTVERIFIED refused = new();
            ServerModule.Current.pClient!.Send_FLPACKET_SERVER_CHARSELECTVERIFIED(client, refused);
            return;
        }

        FLPACKET_SETREPUTATION info = new();
        info.vibe = ServerModule.Current.Players[client].get_reputation();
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
        info.name = name ?? "";

        for (PlayerData? player = ServerModule.Current.Players.traverse_active(null); player != null; player = ServerModule.Current.Players.traverse_active(player))
        {
            ServerModule.Current.pClient!.Send_FLPACKET_SERVER_SETREPUTATION(player.get_client_id(), info);
        }

        SystemEnterMessage selected = new();
        selected.system = ServerModule.Current.Players[client].system;
        selected.client = client;
        SendControllerMessage((int)CONTROLLER_MSG_CHARACTER_SELECTED, selected);

        FLPACKET_CHARSELECTVERIFIED verified = new();
        verified.vibe = (uint)info.vibe;
        verified.accepted = true;
        ServerModule.Current.pClient!.Send_FLPACKET_SERVER_CHARSELECTVERIFIED(client, verified);

        uint affiliation = unchecked((uint)(-1));
        int vibe = ServerModule.Current.Players[client].get_reputation();
        Reputation.Vibe.GetAffiliation(vibe, ref affiliation, false);
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_SHIP_AFFILIATION(client, ServerModule.Current.Players[client].ship, affiliation);

    }

    public override void CreateNewCharacter(SCreateCharacterInfo info, uint client)
    {
        bool created = ServerModule.Current.Players.create_new_character(info, client);
        CharacterInfoReq(client, !created);
    }

    public override void DestroyCharacter(in CHARACTER_ID id, uint client)
    {
        if (ServerModule.Current.Players.is_valid(client))
        {
            ServerModule.Current.Players[client].destroy_character(id, client);
            CharacterInfoReq(client, false);
        }
    }

    public override void GFObjSelect(uint @object, uint client)
    {
        if ((ServerModule.Current.Players[client].@base & 0x3FFFFFFF) == 0 || Universe.get_base(ServerModule.Current.Players[client].@base) == null)
        {
            return;
        }

        ControllerArgs args = new();
        args.id = @object;
        args.client = client;
        SendControllerMessage((int)CONTROLLER_MSG_GF_OBJ_SELECTED, args);
    }

    public override void MissionResponse(uint id, uint type, bool accept, uint client)
    {
        MissionResponseMessage args = new();
        args.id = id;
        args.type = type;
        args.accepted = accept;
        args.client = client;
        SendControllerMessage((int)CONTROLLER_MSG_MISSION_RESPONSE, args);
    }

    public override void RTCDone(uint scene)
    {
        SendControllerMessage((int)CONTROLLER_MSG_RTC_DONE, scene);
    }

    public override void AbortMission(uint client)
    {
        SendControllerMessage((int)CONTROLLER_MSG_ABORT_MISSION, client);
    }

    public override void SaveGame(in CHARACTER_ID id, string? description, uint client)
    {
        if (SinglePlayer() && ServerModule.Current.Players.is_valid(client) && (ServerModule.Current.Players[client].ship & 0x3FFFFFFF) == 0)
        {
            ServerModule.Current.Players[client].save_game(id, description, 0);
        }
    }

    public override void MissionSaveB(uint client, uint slot)
    {
        if (SinglePlayer() && ServerModule.Current.Players.is_valid(client))
        {
            ServerModule.Current.Players[client].save(slot);
        }
    }

    public override void ReqDifficultyScale(float scale, uint client)
    {
        if (SinglePlayer() && ServerModule.Current.Players.is_valid(client))
        {
            ServerModule.Current.Players[client].set_difficulty_scale(scale);
        }
    }

    public void GetServerStats(ServerStats stats)
    {
        uint count = 0;
        for (PlayerData? player = ServerModule.Current.Players.traverse_active(null); player != null; player = ServerModule.Current.Players.traverse_active(player))
        {
            count++;
        }
        stats.players = count;
    }
}

public static partial class Globals
{
    public static double GetGameTime()
    {
        return ServerModule.Current.startTime + ServerModule.Current.elapsedTime;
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

        ServerModule.Current.startTime = seconds;
        ServerModule.Current.gameClock.start();

        Reputation.FreeFeelings();
        Reputation.LoadFeelings(ini);

        SendControllerMessage((int)CONTROLLER_MSG_LOAD_GAME, ini);
    }

    public static void AllocReputationID(ref int id)
    {
        ServerModule module = ServerModule.Current;
        uint i = module.lastReputationID + 1;
        if (i >= REPUTATION_ID_COUNT)
        {
            i = 0;
        }

        bool searching = true;
        while (module.reputationIDs[(int)i])
        {
            if (!searching)
            {
                break;
            }
            if (++i >= REPUTATION_ID_COUNT)
            {
                i = 0;
            }
            if (i == module.lastReputationID)
            {
                searching = false;
            }
        }

        if (!searching)
        {
            id = -1;
            return;
        }
        module.reputationIDs[(int)i] = true;
        module.lastReputationID = i;
        id = (int)i;
    }

    public static void FreeReputationID(int id)
    {
        if (id >= 0 && (uint)id < REPUTATION_ID_COUNT)
        {
            ServerModule.Current.reputationIDs[id] = false;
        }
    }
}

internal static partial class IServer_cpp
{
    internal const string GAME_NAME = "Liberty";
    internal const uint REPUTATION_ID_COUNT = 4096;

    internal static void ReadInitialWorld(string? ini_file)
    {
        INI_Reader ini = new();
        if (!ini.open(ini_file))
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
                    ServerModule.Current.initialWorld = ini.get_value_string()!;
                    found = true;
                }
            }
        }
    }

    internal static void LoadInitialWorld()
    {
        string path = MakePath(global::Liberty.Files.FileSystems.DataFolder.Files!.GetFileName(), ServerModule.Current.initialWorld, null);

        INI_Reader ini = new();
        ini.open(path);
        LoadGameTime(ini);
    }
}

public sealed partial class ServerModule
{
    internal readonly Timing.Delta gameClock = new();
    internal double startTime = 0.0;
    internal double elapsedTime = 0.0;
    internal readonly global::System.Collections.BitArray reputationIDs = new((int)IServer_cpp.REPUTATION_ID_COUNT);
    internal uint lastReputationID = 0;
}
