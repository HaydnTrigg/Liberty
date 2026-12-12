using System.Collections.Generic;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Players;
using static Liberty.Game.Server.ServerChat;
using Liberty.Game.Common.Ai;

namespace Liberty.Game.Server.Space;

public class GameServer : IServer, IChatServer
{
    public GameServer()
    {
    }

    public bool Startup(ServerStartupInfo startup)
    {
        ServerModule.Current._startTime = 0.0;
        ServerModule.Current._gameClock.Start();
        GameRandom.Seed(unchecked((int)global::System.Environment.TickCount64));

        LoadingProgress.Refresh();
        if (NicknameId.Create(GameName) == 0)
        {
            return false;
        }
        ServerModule.Current.Players.Initialize((uint)startup.MaxPlayers, startup.AllowNewPlayers, startup.MultipleCharacters);

        LoadingProgress.Refresh();
        ServerModule.Current._client = startup.Client;
        ServerModule.Current._chatClient = startup.ChatClient;
        if (ServerModule.Current._client == null)
        {
            GameLog.Error("cannot load the client interface");
            return false;
        }

        LoadingProgress.Refresh();

        bool result = DataConfig.Startup(startup.IniPath, null, null) == 0;
        if (result)
        {
            ReadInitialWorld(startup.IniPath);
            Controllers.Load(startup.IniPath);

            LoadingProgress.Refresh();
            if (!GameMode.IsSinglePlayer())
            {
                LoadInitialWorld();
            }

            LoadingProgress.Refresh();
            BaseDatabase.StartupBases();

            LoadingProgress.Refresh();
            ServerSpace.Startup(startup.AllowPvp);

            LoadingProgress.Refresh();
        }

        bool started = ServerModule.Current._client.Startup((uint)startup.MaxPlayers, (uint)startup.Port);

        LoadingProgress.Refresh();
        return result && started;
    }

    public void Shutdown()
    {
        ServerModule.Current.Players.LogoutAll();

        ServerSpace.Shutdown();
        GameObject.ReleaseAll();
        BaseDatabase.ShutdownBases();
        Controllers.Shutdown();
        DataConfig.Shutdown();

        if (ServerModule.Current._client != null)
        {
            ServerModule.Current._client.Shutdown();
            ServerModule.Current._client = null;
        }

        ServerModule.Current.Players.Free();
    }

    public void Update()
    {
        ServerModule.Current._client!.DispatchMessages();
    }

    public void ElapseTime(float seconds)
    {
        double delta = ServerModule.Current._gameClock.ReadDeltaTime();
        if (delta < 0.0)
        {
            delta = 0.0;
        }
        ServerModule.Current._elapsedTime += delta;

        ServerSpace.Update(seconds);
        BaseDatabase.UpdateBases();
        Controllers.Update(seconds);
        GameApi.UpdateTimers(seconds);
    }

    public void Connect(string? address, string? password)
    {
    }

    public void Disconnect(uint client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        if ((ServerModule.Current.Players[client].Location & 0x3FFFFFFF) != 0)
        {
            ServerModule.Current.Server.LocationInfoRequest(ServerModule.Current.Players[client].Location, client, false);
            ServerModule.Current.Server.LocationExit(ServerModule.Current.Players[client].Location, client);
        }
        if ((ServerModule.Current.Players[client].Base & 0x3FFFFFFF) != 0)
        {
            ServerModule.Current.Server.BaseInfoRequest(ServerModule.Current.Players[client].Base, client, false);
            ServerModule.Current.Server.BaseExit(ServerModule.Current.Players[client].Base, client);
        }

        ServerModule.Current.Players.Logout(client);
    }

    public void OnConnect(uint client)
    {
        ServerModule.Current._client!.SendMessageOfTheDay(client, ServerModule.Current.Players.GetMessageOfTheDay());
    }

    public void Login(LoginRequest request, uint client)
    {
        if (!GameMode.IsSinglePlayer() && ServerModule.Current.Players[client].Client != 0)
        {
            return;
        }

        LoginResponsePacket response = new();
        response.Result = ServerModule.Current.Players.Login(request, client);
        if (response.Result == 3)
        {
            Controllers.SendToAll((int)ControllerMessage.Login, client);
        }

        ServerModule.Current._client!.SendLoginResponse(client, response);
    }

    public void RequestCharacterInfo(uint client, bool noCharacters)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        CharacterListPacket packet = new();
        if (!noCharacters)
        {
            ServerModule.Current.Players[client].GetCharacterList(packet);
        }
        ServerModule.Current._client!.SendCharacterInfo(client, packet);
    }

    public void CharacterSkipAutosave(uint client)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Players[client].SetSkipAutosave();
        }
    }

    public uint GetServerId()
    {
        return ServerModule.Current.Players.GetServerId();
    }

    public string? GetServerSignature()
    {
        return ServerModule.Current.Players.GetServerSignature();
    }

    public void CharacterSelect(in CharacterId id, uint client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        if (!ServerModule.Current.Players[client].SelectCharacter(id, client))
        {
            CharacterSelectVerifiedPacket refused = new();
            ServerModule.Current._client!.SendCharacterSelectVerified(client, refused);
            return;
        }

        SetReputationPacket packet = new();
        packet.Vibe = ServerModule.Current.Players[client].GetReputation();
        packet.Relations = new ReputationRelation[Reputation.GroupCount()];

        Reputation.Relation[] relations = new Reputation.Relation[packet.Relations.Length];
        string? name = null;
        Reputation.Vibe.Get(packet.Vibe, ref packet.Affiliation, ref packet.Rank, ref packet.RelationCount,
            relations, packet.FirstName, packet.SecondName, ref name);
        for (int relationIndex = 0; relationIndex < relations.Length; relationIndex++)
        {
            packet.Relations[relationIndex].Group = relations[relationIndex].Group;
            packet.Relations[relationIndex].Feeling = relations[relationIndex].Feelings;
        }
        packet.Name = name ?? "";

        for (PlayerData? player = ServerModule.Current.Players.NextActivePlayer(null); player != null; player = ServerModule.Current.Players.NextActivePlayer(player))
        {
            ServerModule.Current._client!.SendSetReputation(player.GetClientId(), packet);
        }

        SystemEnterMessage selected = new();
        selected.System = ServerModule.Current.Players[client].System;
        selected.Client = client;
        Controllers.SendToAll((int)ControllerMessage.CharacterSelected, selected);

        CharacterSelectVerifiedPacket verified = new();
        verified.Vibe = (uint)packet.Vibe;
        verified.Accepted = true;
        ServerModule.Current._client!.SendCharacterSelectVerified(client, verified);

        uint affiliation = unchecked((uint)(-1));
        int vibe = ServerModule.Current.Players[client].GetReputation();
        Reputation.Vibe.GetAffiliation(vibe, ref affiliation, false);
        ServerModule.Current._client.SendShipAffiliation(client, ServerModule.Current.Players[client].Ship, affiliation);
    }

    public void CreateNewCharacter(NewCharacterRequest request, uint client)
    {
        bool created = ServerModule.Current.Players.CreateNewCharacter(request, client);
        RequestCharacterInfo(client, !created);
    }

    public void DestroyCharacter(in CharacterId id, uint client)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Players[client].DestroyCharacter(id, client);
            RequestCharacterInfo(client, false);
        }
    }

    public void SelectGameflowObject(uint @object, uint client)
    {
        if ((ServerModule.Current.Players[client].Base & 0x3FFFFFFF) == 0 || Universe.GetBase(ServerModule.Current.Players[client].Base) == null)
        {
            return;
        }

        ControllerArguments arguments = new();
        arguments.Id = @object;
        arguments.Client = client;
        Controllers.SendToAll((int)ControllerMessage.GameflowObjectSelected, arguments);
    }

    public void MissionResponse(uint id, uint type, bool accept, uint client)
    {
        MissionResponseMessage response = new();
        response.Id = id;
        response.Type = type;
        response.Accepted = accept;
        response.Client = client;
        Controllers.SendToAll((int)ControllerMessage.MissionResponse, response);
    }

    public void RtcDone(uint scene)
    {
        Controllers.SendToAll((int)ControllerMessage.RtcDone, scene);
    }

    public void AbortMission(uint client)
    {
        Controllers.SendToAll((int)ControllerMessage.AbortMission, client);
    }

    public void SaveGame(in CharacterId id, string? description, uint client)
    {
        if (GameMode.IsSinglePlayer() && ServerModule.Current.Players.IsLoggedIn(client) && (ServerModule.Current.Players[client].Ship & 0x3FFFFFFF) == 0)
        {
            ServerModule.Current.Players[client].SaveGame(id, description, 0);
        }
    }

    public void MissionSaveB(uint client, uint saveStringId)
    {
        if (GameMode.IsSinglePlayer() && ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Players[client].Save(saveStringId);
        }
    }

    public void RequestDifficultyScale(float scale, uint client)
    {
        if (GameMode.IsSinglePlayer() && ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Players[client].SetDifficultyScale(scale);
        }
    }

    public void GetServerStatistics(ServerStatistics stats)
    {
        uint count = 0;
        for (PlayerData? player = ServerModule.Current.Players.NextActivePlayer(null); player != null; player = ServerModule.Current.Players.NextActivePlayer(player))
        {
            count++;
        }
        stats.PlayerCount = count;
    }

    public static double GetGameTime()
    {
        return ServerModule.Current._startTime + ServerModule.Current._elapsedTime;
    }

    public static void SaveGameTime(ISave? save)
    {
        save!.WriteHeader("Time");
        save.WriteFloat("seconds", (float)GetGameTime());
        Reputation.Save(save);
        Controllers.SendToAll((int)ControllerMessage.SaveGame, save.GetHandle());
    }

    public static void LoadGameTime(IniFileReader ini)
    {
        IniFileReader.State state = new();
        ini.GetState(state);
        double seconds = 0.0;
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Time"))
            {
                ini.ReadValue();
                seconds = ini.GetValueFloat(0);
                break;
            }
        }
        ini.SetState(state);

        ServerModule.Current._startTime = seconds;
        ServerModule.Current._gameClock.Start();

        Reputation.FreeFeelings();
        Reputation.LoadFeelings(ini);

        Controllers.SendToAll((int)ControllerMessage.LoadGame, ini);
    }

    internal const string GameName = "Liberty";

    internal static void ReadInitialWorld(string? iniFile)
    {
        IniFileReader ini = new();
        if (!ini.Open(iniFile))
        {
            return;
        }

        bool found = false;
        while (!found && ini.ReadHeader())
        {
            if (!ini.IsHeader(GameName))
            {
                continue;
            }
            while (!found && ini.ReadValue())
            {
                if (ini.IsValue("initial_world"))
                {
                    ServerModule.Current._initialWorld = ini.GetValueString()!;
                    found = true;
                }
            }
        }
    }

    internal static void LoadInitialWorld()
    {
        string path = PlayerFiles.MakePath(global::Liberty.Files.FileSystems.DataFolder.Files!.GetFileName(), ServerModule.Current._initialWorld, null);

        IniFileReader ini = new();
        ini.Open(path);
        LoadGameTime(ini);
    }

    public virtual void SubmitChat(ChatId from, uint size, byte[]? rdl, ChatId recipient, int system)
    {
        if (recipient == ChatId.GroupControl)
        {
            HandleGroupMessage(from, size, rdl);
            return;
        }

        string text = "";
        new BinaryRdlReader().ExtractTextFromBuffer(ref text, MaximumTextLength, rdl, size);
        if (text.StartsWith('/'))
        {
            ChatMessage message = new ChatMessage { Sender = from, Recipient = recipient, Rdl = rdl, Size = size, Changed = false };
            if (RunCommands(message, text.Substring(1)))
            {
                if (!message.Changed)
                {
                    return;
                }
                from = message.Sender;
                recipient = message.Recipient;
                rdl = message.Rdl;
                size = message.Size;
            }
        }

        uint client = from.Id;
        PlayerData? player = null;
        RenderDisplayList list = new RenderDisplayList();
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            player = ServerModule.Current.Players[client];
            list.Nodes.Add(new RdlEntry(new StyleNode(StylePlayerName)));
            list.Nodes.Add(new RdlEntry(new TextNode(player.HasCharacter() ? player.GetCharacterName()! : "<unnamed>", -1)));
        }
        else
        {
            list.Nodes.Add(new RdlEntry(new StyleNode(StyleConsoleName)));
            list.Nodes.Add(new RdlEntry(new TextNode("CONSOLE", -1)));
        }
        list.Nodes.Add(new RdlEntry(new TextNode(": ", -1)));

        byte[] chatBuffer = ServerModule.Current._chatBuffer;
        BinaryRdlWriter writer = new();
        uint total = 0;
        if (!writer.WriteBuffer(list, chatBuffer, (uint)chatBuffer.Length, ref total))
        {
            GameLog.Notice("Failed to encode chat sender name.");
            return;
        }

        if (size > (uint)chatBuffer.Length - total)
        {
            TextRenderAttributes attributes = new TextRenderAttributes();
            attributes.Flags = 0x11;
            attributes.Color = 0x1D1DBF;
            list.Nodes.Add(new RdlEntry(new TextAttributesNode(attributes, 0xFFFFFFFF, 0)));
            list.Nodes.Add(new RdlEntry(new TextNode("<message too big>", -1)));
            if (!writer.WriteBuffer(list, chatBuffer, (uint)chatBuffer.Length, ref total))
            {
                GameLog.Notice("Failed to encode \"too big chat\" error message.");
                return;
            }
        }
        else
        {
            new global::System.ReadOnlySpan<byte>(rdl, 0, (int)size).CopyTo(new global::System.Span<byte>(chatBuffer, (int)total, (int)size));
            total += size;
        }

        if (!recipient.IsChannel)
        {
            ChatToPlayer(from, recipient, total);
        }
        else if (recipient == ChatId.Universe)
        {
            ChatToUniverse(player, recipient, total);
        }
        else if (recipient == ChatId.System)
        {
            ChatToSystem(player, system, recipient, total);
        }
        else if (recipient == ChatId.Local)
        {
            ChatToLocal(player, client, from, recipient, total);
        }
        else if (recipient == ChatId.Group)
        {
            ChatToGroup(player, total);
        }
        else
        {
            GameLog.Notice("Received message to unknown chat list. Ignoring.");
        }
    }

    public void SystemSwitchOutComplete(uint ship, uint client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        ServerObject? @object = null;
        StarSystem? system = null;
        if ((player.Base & ServerSpace.IdMask) != 0 || (player.Ship & ServerSpace.IdMask) == 0 || !ServerSpace.FindObject(ship, ref @object, ref system) ||
            system == null || @object.CommonSimpleObject().GetOwnerPlayer() != client)
        {
            return;
        }

        ServerShip jumping = (ServerShip)@object;
        ServerObject? gate = system.Find(jumping.JumpGate, ObjectType.Gates);
        Solar? solar = gate != null ? ObjectCast.To<Solar>(gate) : null;
        if (solar == null)
        {
            return;
        }

        uint toSystem = solar.JumpSystem;
        IdString arrival = new();
        arrival.Id = solar.JumpDestinationObject;

        StarSystem? destination = ServerSpace.FindStarSystem(toSystem);
        if (destination == null)
        {
            GameLog.Error("FATAL: Couldn't find gate destination system!");
            return;
        }

        ShipJumpedMessage jumped = new();
        jumped.System = system.GetId();
        jumped.Ship = ship;
        jumped.Gate = jumping.JumpGate;
        Controllers.SendToAll((int)ControllerMessage.ShipJumped, jumped);

        PhysicsSystem.CreateParameters parameters = new();
        system.RemoveShip(@object, parameters);
        system.Leave(client, toSystem);
        destination.Enter(client);

        ServerObject? arrivalObject = destination.FindSolar(arrival.Id);
        Vector position = default;
        Matrix3 orientation = default;
        if (arrivalObject != null)
        {
            ((ServerSolar)arrivalObject).GetArrivalPoint(ref position, ref orientation);
        }
        else
        {
            GameLog.Error($"Couldn't find arrival gate {arrival.GetString()}.");
            position = new Vector(0.0f, 0.0f, 0.0f);
            orientation = Matrix3.Identity;
        }

        destination.AddShip(@object, parameters, position, orientation);
        destination.JumpIn(@object, arrivalObject, position, orientation);
        player.System = toSystem;

        SystemEnterMessage enter = new();
        enter.System = destination.GetId();
        enter.Client = client;
        enter.FromSystem = system.GetId();
        enter.Gate = arrivalObject != null ? arrivalObject.GetId() : 0;
        enter.Position = position;
        Controllers.SendToAll((int)ControllerMessage.SystemEnter, enter);

        player.Save();
    }

    public void RequestCreateShip(uint client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if ((player.CreatedShip & ServerSpace.IdMask) != 0)
        {
            ServerModule.Current._client!.SendRequestCreateShipResponse(client, true, player.CreatedShip);
            return;
        }

        uint id = 0;
        bool valid = false;
        IdMaker? idMaker = IdMaker.GetInstance();
        if (idMaker != null)
        {
            id = idMaker.AllocateObjectId();
            valid = (id & ServerSpace.IdMask) != 0;
        }

        player.CreatedShip = id;
        ServerModule.Current._client!.SendRequestCreateShipResponse(client, valid, id);
    }

    public void LaunchComplete(uint baseId, uint ship)
    {
        ServerObject? @object = ServerSpace.FindGameObject(ship);
        if (@object != null)
        {
            @object.ReportLaunchComplete(baseId);
        }
    }

    public void JumpInComplete(uint systemId, uint ship)
    {
        ServerObject? @object = ServerSpace.FindGameObject(ship);
        if (@object != null)
        {
            @object.ReportJumpInComplete(systemId);
        }
    }

    public void PlayerLaunch(uint ship, uint client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if ((player.Ship & ServerSpace.IdMask) != 0 || (player.CreatedShip & ServerSpace.IdMask) == 0 || ship != player.CreatedShip)
        {
            return;
        }

        StarSystem? system = ServerSpace.FindStarSystem(player.System);
        if (system == null)
        {
            return;
        }

        player.PrepareLaunch();
        system.Enter(client);

        PlayerLaunchMessage launchMessage = default;
        launchMessage.Client = client;
        Controllers.SendToAll((int)ControllerMessage.PlayerLaunch, launchMessage);

        NewShipInfo create = new();
        create.Info.ArchetypeId = player.GetShipArchetype();
        create.Info.GroupId = ServerModule.Current.Players.GetGroupId(client);

        Archetype.Ship? archetype = Archetype.GetShip(create.Info.ArchetypeId);
        archetype.Load();

        Vector mount = new Vector(0.0f, 0.0f, 0.0f);
        Hierarchy.ArchetypeHardpointPosition(archetype.EngineIndex, "HpMount", ref mount);

        uint dockObject = 0;
        int dockIndex = -1;
        ServerSpace.GetLaunchPosition(client, ref dockObject, ref dockIndex, ref create.Info.Position, ref create.Info.Orientation);
        mount = new Matrix3(create.Info.Orientation) * mount;
        create.Info.Position = create.Info.Position - mount;

        LaunchPacket launch = new();
        launch.Ship = ship;
        launch.DockObject = dockObject;
        launch.DockIndex = (uint)dockIndex;
        launch.Orientation = create.Info.Orientation;
        launch.Position = create.Info.Position;
        ServerModule.Current._client!.SendLaunch(client, launch);

        if (!GameMode.IsSinglePlayer())
        {
            ServerModule.Current._client!.SendShipGroup(client, ship, create.Info.GroupId);

            uint affiliation = unchecked((uint)(-1));
            int reputation = player.ReputationId;
            Reputation.Vibe.GetAffiliation(reputation, ref affiliation, false);
            ServerModule.Current._client!.SendShipAffiliation(client, ship, affiliation);
        }

        create.Info.Velocity = new Vector(0.0f, 0.0f, 0.0f);
        create.Info.Id = ship;
        create.Info.OwnerPlayer = client;
        create.Info.AngularVelocity = new Vector(0.0f, 0.0f, 0.0f);
        create.Info.Vibe = player.ReputationId;
        create.Info.Costume = player.CommCostume;
        create.Info.VoiceId = NicknameId.Create(player.Voice);
        create.Info.HitPoints = FloatToInt(player.GetRelativeHealth() * archetype.HitPoints);
        create.Info.Equipment.CopyFrom(new EquipmentItemVector(player.GetEquipmentDescriptionList()));
        create.Info.CollisionGroups.Clear();
        create.Info.CollisionGroups.AddRange(player.GetCollisionGroups());

        uint rank = 0;
        Reputation.Vibe.GetRank(create.Info.Vibe, ref rank);
        create.Info.Rank = rank;

        ServerShip? newShip = system.CreateShip(create);
        archetype.Release();

        if (dockObject != 0)
        {
            newShip.SetLaunchInvulnerable();
        }

        if (GameMode.IsSinglePlayer())
        {
            newShip.Link.CommonObject.BeamObject(create.Info.Position, new Matrix3(create.Info.Orientation), false);
        }

        player.Ship = create.Info.Id;

        PlayerLaunchedMessage launched = new();
        launched.Client = client;
        launched.System = system.GetId();
        launched.DockObject = dockObject;
        launched.DockIndex = dockIndex;
        Controllers.SendToAll((int)ControllerMessage.PlayerLaunched, launched);
    }

    public void Dock(uint @base, uint client)
    {
        ServerObject? @object = null;
        StarSystem? system = null;
        if (!ServerSpace.FindObject(ServerModule.Current.Players[client].Ship, ref @object, ref system))
        {
            return;
        }

        Universe.Base? universeBase = Universe.GetBase(@base);
        if (universeBase == null)
        {
            return;
        }

        system.QueueDock(@object, null, @base, true);
        if (universeBase.GetSystem() == ServerModule.Current.Players[client].System)
        {
            return;
        }

        system.Update(0.2f);
        ServerModule.Current.Players[client].FlushVisits();

        SystemExitMessage exit = new();
        exit.System = system.GetId();
        exit.Client = client;
        exit.ToSystem = universeBase.GetSystem();
        Controllers.SendToAll((int)ControllerMessage.SystemExit, exit);

        ServerModule.Current.Players[client].System = exit.ToSystem;

        SystemEnterMessage enter = new();
        enter.System = exit.ToSystem;
        enter.Client = client;
        enter.FromSystem = system.GetId();
        enter.Gate = 0;
        Controllers.SendToAll((int)ControllerMessage.SystemEnter, enter);
    }

    public void UpdateObject(ObjectUpdateInfo update, uint client)
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        StarSystem? system = ServerSpace.FindObjectSystem(update.ObjectId);
        if (system != null && (!ServerModule.Current.Players.IsLoggedIn(client) || ServerModule.Current.Players[client].CheckPosition(update.Position)))
        {
            system.UpdateObject(update, client);
        }
    }

    public void MunitionCollision(MunitionCollisionInfo collision, uint client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if ((player.Ship & ServerSpace.IdMask) == 0 || player.GetRelativeHealth() <= 0.0001)
        {
            return;
        }

        StarSystem? system = ServerSpace.FindObjectSystem(collision.Target);
        if (system != null)
        {
            system.MunitionCollision(collision);
        }
    }

    public void ObjectCollision(in ObjectCollisionInfo collision)
    {
        ServerObject? @object = null;
        StarSystem? system = null;
        if (ServerSpace.FindObject(collision.Target, ref @object, ref system) && system != null)
        {
            system.ObjectCollision(collision, @object);
        }
    }

    public void BadlandsCollision(in BadlandsCollisionInfo collision)
    {
        StarSystem? system = ServerSpace.FindObjectSystem(collision.Object);
        if (system != null)
        {
            system.BadlandsCollision(collision);
        }
    }

    public void MineAsteroid(uint systemId, in Vector position, uint crateId, uint lootId, uint count)
    {
        StarSystem? system = ServerSpace.FindStarSystem(systemId);
        if (system != null)
        {
            system.SpawnLoot(position, crateId, lootId, count);
        }
    }

    public void Hail(uint ship, uint target, uint system)
    {
        ServerObject? @object = null;
        StarSystem? shipSystem = null;
        if (ServerSpace.FindObject(ship, ref @object, ref shipSystem))
        {
            HailMessage message = new();
            message.Ship = ship;
            message.Target = target;
            message.System = system;
            Controllers.SendToAll((int)ControllerMessage.Hail, message);
        }
    }

    public void CommComplete(uint sender, uint receiver, uint line, CommResult result)
    {
        CommCompleteMessage message = new();
        StarSystem? system = ServerSpace.FindObjectSystem(receiver);
        if (system == null)
        {
            system = ServerSpace.FindObjectSystem(sender);
        }
        if (system != null)
        {
            message.System = system.GetId();
        }

        message.Receiver = receiver;
        message.Sender = sender;
        message.Line = line;
        message.Result = (int)result;
        Controllers.SendToAll((int)ControllerMessage.CommComplete, message);
    }

    public void RequestEvent(int type, uint ship, uint target, uint parameter, bool noTimeout)
    {
        ServerObject? @object = ServerSpace.FindGameObject(ship);
        if (@object != null)
        {
            @object.RequestEvent((uint)type, target, parameter, noTimeout, null);
        }
    }

    public void RequestCancel(int type, uint ship, uint target, uint parameter)
    {
        ServerObject? @object = ServerSpace.FindGameObject(ship);
        if (@object != null)
        {
            @object.RequestCancel((uint)type, target, parameter);
        }
    }

    public void ActivateEquipment(uint client, ActivateEquipmentRequest request)
    {
        ServerObject? ship = LiveShip(request.Ship);
        if (ship != null)
        {
            ship.ToggleItem(request.Id, request.Activate, (int)client);
        }
    }

    public void ActivateCruise(uint client, ActivateCruiseRequest request)
    {
        ServerObject? ship = LiveShip(request.Ship);
        if (ship != null)
        {
            ship.ToggleCruise(request.Activate, request.Disrupted, (int)client);
        }
    }

    public void ActivateThrusters(uint client, ActivateThrustersRequest request)
    {
        ServerObject? ship = LiveShip(request.Ship);
        if (ship != null)
        {
            ship.ToggleThrusters(request.Activate, (int)client);
        }
    }

    public void GoTradelane(uint client, GoTradelaneRequest request)
    {
        if (request.Ship != ServerModule.Current.Players[client].Ship)
        {
            return;
        }

        StarSystem? system = ServerSpace.FindObjectSystem(request.Ship);
        if (system != null)
        {
            system.GoTradelane(request.Ship, request.FirstRing, request.SecondRing, request.Instant);
        }
    }

    public void StopTradelane(uint client, uint ship, uint firstRing, uint secondRing)
    {
        if (ship != ServerModule.Current.Players[client].Ship)
        {
            return;
        }

        StarSystem? system = ServerSpace.FindObjectSystem(ship);
        if (system != null)
        {
            system.StopTradelane(ship, firstRing, secondRing);
        }
    }

    public void TractorObjects(uint client, TractorRequest request)
    {
        ServerObject? ship = LiveShip(request.Ship);
        if (ship == null)
        {
            return;
        }

        List<SpaceObject> objects = [];
        foreach (uint id in request.Objects)
        {
            ServerObject? target = ServerSpace.FindGameObject(id);
            if (target != null)
            {
                objects.Add(target);
            }
        }
        ship.TractorObjects(request.Tractor, objects, (int)client);
    }

    public void SetTarget(uint client, SetTargetRequest request)
    {
        ServerObject? ship = LiveShip(request.Ship);
        if (ship == null)
        {
            return;
        }

        if (request.Slot == SubObjectIds.None)
        {
            ship.SetTarget(ServerSpace.FindGameObject(request.Target), request.SubObjectId, (int)client);
        }
        else
        {
            ship.SetGunTarget(request.Slot, ServerSpace.FindGameObject(request.Target), request.SubObjectId, (int)client);
        }
    }

    public void JettisonCargo(uint client, JettisonCargoRequest request)
    {
        ServerObject? ship = LiveShip(request.Ship);
        if (ship != null)
        {
            ServerModule.Current.Players[client].TerminateTrade();
            ship.JettisonCargo(request.Slot, request.Count, client);
        }
    }

    public void FireWeapon(uint client, FireWeaponRequest request)
    {
        ServerObject? ship = LiveShip(request.Object);
        if (ship != null)
        {
            ServerModule.Current.Players[client].TerminateTrade();
            ship.FireWeapons(global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(request.HardpointIds), (uint)request.HardpointIds.Count, request.Target, (int)client);
        }
    }

    public void RequestUseItem(in UseItemRequest request, uint client)
    {
        ServerObject? ship = LiveShip(request.Ship);
        if (ship != null && ship.UseItem(request.Id, request.Count, (int)client) == 0)
        {
            ServerModule.Current.Players[client].TerminateTrade();
        }
    }

    public void RequestInvincibility(uint ship, bool enable, InvincibilityReason reason, uint client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client) || ServerModule.Current.Players[client].Ship != ship)
        {
            return;
        }

        Invulnerability invulnerability = default;
        invulnerability.Id = (uint)reason;
        invulnerability.Invulnerable = enable;
        invulnerability.PlayerProof = enable;
        invulnerability.MaxHitPointsLoss = enable ? 0.0f : 1.0f;

        if (enable)
        {
            if ((uint)reason == Invulnerability.Docking)
            {
                StarSystem? system = ServerSpace.FindStarSystem(ServerModule.Current.Players[client].System);
                if (system == null)
                {
                    return;
                }

                global::System.Collections.Generic.List<SpaceObject?> docks = new();
                system.FindDocking(docks, 0);
                bool docking = false;
                foreach (SpaceObject? dock in docks)
                {
                    if (((ServerEquippedObject)dock).IsDocking(ship))
                    {
                        docking = true;
                        break;
                    }
                }
                if (!docking)
                {
                    return;
                }
            }
            else if ((uint)reason != Invulnerability.CutScene)
            {
                return;
            }
        }

        ServerObject? @object = LiveShip(ship);
        if (@object != null)
        {
            @object.SetInvulnerability(invulnerability);
        }
    }

    public void SetManeuver(uint client, in SetManeuverRequest request)
    {
        ServerObject? @object = ServerSpace.FindGameObject(request.Ship);
        EquippedObject? equippedObject = @object != null ? ObjectCast.To<EquippedObject>(@object) : null;
        if (equippedObject == null)
        {
            return;
        }

        BehaviorManager? behavior = equippedObject.GetBehaviorInterface();
        if (behavior != null)
        {
            BehaviorEvent message = new();
            message.Type = BehaviorMessage.Maneuver;
            message.Data = new ManeuverEvent { Maneuver = request.Maneuver };
            behavior.Receive(message);
        }

        if (GameMode.IsSinglePlayer())
        {
            ManeuverMessage maneuver = new();
            maneuver.Ship = request.Ship;
            maneuver.Maneuver = request.Maneuver;
            maneuver.Client = client;
            Controllers.SendToAll((int)ControllerMessage.Maneuver, maneuver);
        }
    }

    public void SetWeaponGroup(uint client, string groups)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Players[client].SetWeaponGroups(groups);
        }
    }

    public void SetVisitedState(uint client, global::System.Collections.Generic.List<VisitEntry> visits)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        foreach (VisitEntry visit in visits)
        {
            ServerModule.Current.Players[client].SetVisit(visit.Id, visit.Flags);
        }
    }

    public void RequestBestPath(uint client, BestPath request)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client) || request.Waypoints.Count < 2)
        {
            return;
        }

        BestPathMessage message = new();
        message.Client = client;
        message.Id = request.Id;
        message.FromSystem = request.Waypoints[0].System;
        message.ToSystem = request.Waypoints[1].System;
        message.From = request.Waypoints[0].Position;
        message.To = request.Waypoints[1].Position;
        Controllers.SendToAll((int)ControllerMessage.BestPath, message);
    }

    public void RequestPlayerStats(uint client)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            uint player = client;
            Controllers.SendToAll((int)ControllerMessage.PlayerStats, player);
        }
    }

    public void PopUpDialog(uint client, uint button)
    {
        PopUpDialogMessage message = default;
        message.Client = client;
        message.Button = button;
        Controllers.SendToAll((int)ControllerMessage.PopupDialog, message);
    }

    public void RequestGroupPositions(uint client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        global::System.Collections.Generic.List<GroupPosition> positions = new();
        PlayerGroup? group = ServerModule.Current.Players[client].Group;
        if (group != null)
        {
            int count = (int)group.GetMemberCount();
            for (int memberIndex = 0; memberIndex < count; memberIndex++)
            {
                uint member = group.GetMember(memberIndex);
                if (member == client)
                {
                    continue;
                }

                PlayerData player = ServerModule.Current.Players[member];
                GroupPosition position = new();
                position.System = player.System;
                position.Reputation = player.ReputationId;
                if (player.Ship != 0)
                {
                    StarSystem? system = ServerSpace.FindStarSystem(player.System);
                    ServerObject? @object = system != null ? system.Find(player.Ship, ObjectType.Ships) : null;
                    if (@object != null)
                    {
                        position.Position = @object.GetPosition();
                    }
                }
                else
                {
                    position.Base = player.Base;
                }
                positions.Add(position);
            }
        }

        ServerModule.Current._client!.SendRequestGroupPositions(client, positions);
    }

    public void SetMissionLog(uint client, MissionLogData log)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Players[client].SetMissionLog(log);
        }
    }

    public void SetInterfaceState(uint client, int state)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Players[client].InterfaceState = state;
        }
    }

    public void RequestRankLevel(uint client)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current._client!.SendRequestRankLevel(client, GameMode.IsSinglePlayer() ? ServerModule.Current.Players[client].GetRank() : -1);
        }
    }

    public void ScanCargo(uint scanner, uint target)
    {
        ScanCargoMessage message = default;
        message.Scanner = scanner;
        message.Target = target;
        Controllers.SendToAll((int)ControllerMessage.ScanCargo, message);
    }

    public void InitiateTrade(uint client, uint target)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(target) || ServerModule.Current.Players[target].TradePartner != client || client == target)
        {
            TerminateTrade(client, TradeResult.Refused);
            return;
        }

        if (ServerModule.Current.Players[client].TradeOffer != null)
        {
            TerminateTrade(client, TradeResult.Ended);
        }

        if (ServerModule.Current.Players[target].TradeOffer != null)
        {
            ServerModule.Current._client!.PlayerTerminateTrade(client, TradeResult.Busy);
            return;
        }

        PlayerTradeOffer offer = new();
        PlayerTradeOffer other = new();
        offer.SetTargetPlayerId(target);
        offer.TargetOffer = other;
        other.SetTargetPlayerId(client);
        other.TargetOffer = offer;
        ServerModule.Current.Players[client].TradeOffer = offer;
        ServerModule.Current.Players[target].TradeOffer = other;

        StopTradeRequest(target);
        ServerModule.Current._client!.PlayerInitiateTrade(client, ServerModule.Current.Players[target].Ship);
        ServerModule.Current._client!.PlayerInitiateTrade(target, ServerModule.Current.Players[client].Ship);
    }

    public void TerminateTrade(uint client, TradeResult result)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerTradeOffer? offer = ServerModule.Current.Players[client].TradeOffer;
        if (offer != null)
        {
            ServerModule.Current.Players[client].TradeOffer = null;

            uint partner = offer.GetTargetPlayerId();
            PlayerTradeOffer? other = partner != 0 ? offer.GetTargetOffer() : null;
            if (other != null)
            {
                ServerModule.Current.Players[partner].TradeOffer = null;
                other.Delete();
                ServerModule.Current._client!.PlayerTerminateTrade(partner, result);
            }
            offer.Delete();
        }
        ServerModule.Current._client!.PlayerTerminateTrade(client, result);
    }

    public void AcceptTrade(uint client, bool accept)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerTradeOffer? offer = ServerModule.Current.Players[client].TradeOffer;
        if (offer == null)
        {
            return;
        }

        offer.SetAccepted(accept);

        PlayerData player = ServerModule.Current.Players[client];
        PlayerData partner = ServerModule.Current.Players[offer.GetTargetPlayerId()];
        ServerModule.Current._client!.PlayerAcceptTrade(offer.GetTargetPlayerId(), player.Ship, accept);

        PlayerTradeOffer? other = partner.TradeOffer;
        if (!other.GetAccepted() || !offer.GetAccepted())
        {
            return;
        }

        if (offer.GetMoneyOffered() > (uint)player.GetMoney() ||
            other.GetMoneyOffered() > (uint)partner.GetMoney())
        {
            TerminateTrade(client, TradeResult.Missing);
            return;
        }

        ServerObject? ship = ServerSpace.FindGameObject(player.Ship);
        ServerObject? partnerShip = ServerSpace.FindGameObject(partner.Ship);
        Ship? commonShip = ObjectCast.To<Ship>(ship);
        Ship? partnerCommonShip = ObjectCast.To<Ship>(partnerShip);

        if (!HasOffered(player, offer) || !HasOffered(partner, other))
        {
            TerminateTrade(client, TradeResult.Missing);
            return;
        }

        int offered = FloatToInt(offer.GetEquipment().GetCargoSpaceOccupied());
        int received = FloatToInt(other.GetEquipment().GetCargoSpaceOccupied());
        int capacity = FloatToInt(Archetype.GetShip(player.GetShipArchetype()).HoldSize);
        int playerSpace = FloatToInt(capacity - player.GetEquipmentDescriptionList().GetCargoSpaceOccupied()) - received + offered;
        int partnerCapacity = FloatToInt(Archetype.GetShip(partner.GetShipArchetype()).HoldSize);
        int partnerSpace = FloatToInt(partnerCapacity - partner.GetEquipmentDescriptionList().GetCargoSpaceOccupied()) - offered +
            received;
        if (playerSpace < 0 || partnerSpace < 0)
        {
            TerminateTrade(client, TradeResult.NoRoom);
            return;
        }

        player.AdjustCash((int)(other.GetMoneyOffered() - offer.GetMoneyOffered()), true);
        partner.AdjustCash((int)(offer.GetMoneyOffered() - other.GetMoneyOffered()), true);
        HandOver(player, partner, offer);
        HandOver(partner, player, other);

        commonShip.SyncCargo(player.GetEquipmentDescriptionList());
        partnerCommonShip.SyncCargo(partner.GetEquipmentDescriptionList());

        StarSystem? system = ServerSpace.FindObjectSystem(commonShip.GetId());
        system.SendCargo(ship);
        system.SendCargo(partnerShip);
        TerminateTrade(client, TradeResult.Done);
    }

    public void SetTradeMoney(uint client, uint money)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerTradeOffer? offer = ServerModule.Current.Players[client].TradeOffer;
        if (offer == null)
        {
            TerminateTrade(client, TradeResult.Refused);
            return;
        }

        if (offer.GetTargetOffer() != null)
        {
            offer.GetTargetOffer().SetAccepted(false);
        }
        offer.SetMoneyOffered(money);
        offer.SetAccepted(false);
        ServerModule.Current._client!.PlayerSetTradeMoney(client, ServerModule.Current.Players[client].Ship, money);
        ServerModule.Current._client!.PlayerSetTradeMoney(offer.GetTargetPlayerId(), ServerModule.Current.Players[client].Ship, money);
    }

    public void AddTradeEquipment(uint client, EquipmentItem item)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerTradeOffer? offer = ServerModule.Current.Players[client].TradeOffer;
        if (offer == null)
        {
            TerminateTrade(client, TradeResult.Refused);
            return;
        }

        if (offer.GetTargetOffer() != null)
        {
            offer.GetTargetOffer().SetAccepted(false);
        }
        offer.Equipment.AddEquipmentItem(item, GoodList.IsCombinable(item.GetArchetypeId()));
        offer.SetAccepted(false);
        ServerModule.Current._client!.PlayerAddTradeEquipment(client, ServerModule.Current.Players[client].Ship, item);
        ServerModule.Current._client!.PlayerAddTradeEquipment(offer.GetTargetPlayerId(), ServerModule.Current.Players[client].Ship, item);
    }

    public void RemoveTradeEquipment(uint client, EquipmentItem item)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerTradeOffer? offer = ServerModule.Current.Players[client].TradeOffer;
        if (offer == null)
        {
            TerminateTrade(client, TradeResult.Refused);
            return;
        }

        if (offer.GetTargetOffer() != null)
        {
            offer.GetTargetOffer().SetAccepted(false);
        }

        EquipmentItem? cargo = offer.Equipment.FindMatchingCargo(item.GetArchetypeId(), item.GetCount(), item.GetStatus());
        if (cargo != null)
        {
            offer.Equipment.RemoveEquipmentItem(cargo.GetId(), item.GetCount());
        }
        offer.SetAccepted(false);
        ServerModule.Current._client!.PlayerRemoveTradeEquipment(client, ServerModule.Current.Players[client].Ship, item);
        ServerModule.Current._client!.PlayerRemoveTradeEquipment(offer.GetTargetPlayerId(), ServerModule.Current.Players[client].Ship, item);
    }

    public void RequestTrade(uint client, uint target)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client) || !ServerModule.Current.Players.IsLoggedIn(target) || ServerModule.Current.Players[client].TradeOffer != null)
        {
            return;
        }

        if (ServerModule.Current.Players[target].TradePartner == client)
        {
            InitiateTrade(client, target);
        }
        else
        {
            ServerModule.Current.Players[client].RequestTrade(target);
        }
    }

    public void StopTradeRequest(uint client)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current._client!.PlayerTerminateTrade(client, TradeResult.Stopped);
            ServerModule.Current.Players[client].StopTradeRequest(true);
        }
    }

    internal static ServerObject? LiveShip(uint id)
    {
        ServerObject? @object = ServerSpace.FindGameObject(id);
        return @object != null && !@object.IsDead() ? @object : null;
    }

    internal static bool HasOffered(PlayerData player, PlayerTradeOffer? offer)
    {
        EquipmentItemList items = player.GetEquipmentDescriptionList().Clone();
        foreach (EquipmentItem item in offer.GetEquipment().Equip)
        {
            EquipmentItem? cargo = items.FindMatchingCargo(item.GetArchetypeId(), item.GetCount(), item.GetStatus());
            if (cargo == null)
            {
                return false;
            }
            items.RemoveEquipmentItem(cargo.GetId(), item.GetCount());
        }
        return true;
    }

    internal static void HandOver(PlayerData from, PlayerData receiver, PlayerTradeOffer? offer)
    {
        foreach (EquipmentItem item in offer.GetEquipment().Equip)
        {
            from.RemoveCargo(item.GetArchetypeId(), item.GetCount(), item.GetStatus(), true);
            receiver.AddCargo(item.GetArchetypeId(), item.GetCount(), item.GetStatus(), false, true);
        }
    }

    public void RequestShipArchetype(uint archetypeId, uint client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].SetShipArchetype(archetypeId);
        }
    }

    public void RequestHullStatus(float status, uint client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client) || !MayOutfit(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if ((player.Base & 0x3FFFFFFF) != 0)
        {
            player.SetHullStatus(status < 0.0f ? 0.0f : status, true);
        }
    }

    public void RequestCollisionGroups(List<CollisionGroupState> groups, uint client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].SetCollisionGroups(groups);
        }
    }

    public void RequestEquipment(EquipmentItemList equipment, uint client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].SetEquipment(equipment);
        }
    }

    public void RequestAddItem(uint goodId, string? hardpoint, int count, float status, bool mounted, uint client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].AddItem(goodId, new CacheString(hardpoint), count, status, mounted, false, true);
        }
    }

    public void RequestRemoveItem(ushort slotId, int count, uint client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].RemoveItem(slotId, count, false);
        }
    }

    public void RequestModifyItem(ushort slotId, string? hardpoint, int count, float status, bool mounted, uint client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].ModifyItem(slotId, new CacheString(hardpoint), count, status, mounted);
        }
    }

    public void RequestSetCash(int cash, uint client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].SetMoney(cash);
        }
    }

    public void RequestChangeCash(int delta, uint client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].AdjustCash(delta, false);
        }
    }

    public void BaseEnter(uint baseId, uint client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if ((player.EnteredBase & 0x3FFFFFFF) != 0)
        {
            return;
        }

        Universe.Base? @base = Universe.GetBase(baseId);
        if (@base == null)
        {
            return;
        }

        uint lastBase = player.LaunchBase;
        if (lastBase != 0 && baseId != 0 && lastBase != baseId)
        {
            uint lastSystem = player.System;
            uint system = @base.GetSystem();

            SystemExitMessage exit = new() { System = lastSystem, ToSystem = system, Client = client };
            Controllers.SendToAll((int)ControllerMessage.SystemExit, exit);

            player.System = system;

            SystemEnterMessage enter = new();
            enter.System = system;
            enter.FromSystem = lastSystem;
            enter.Client = client;
            Controllers.SendToAll((int)ControllerMessage.SystemEnter, enter);
        }

        player.Base = baseId;
        player.LastBase = baseId;
        player.EnteredBase = baseId;
        BaseDatabase.Get().EnterBase(baseId);
        SendPlaceMessage(ControllerMessage.BaseEnter, baseId, client);

        if (!GameMode.IsSinglePlayer())
        {
            player.UpdateWorth();
            player.StoreLandingEquipment();
        }
    }

    public void BaseExit(uint baseId, uint client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        uint @base = player.EnteredBase;
        if ((@base & 0x3FFFFFFF) == 0 || baseId != @base)
        {
            player.SendNullPacket();
            return;
        }

        if ((player.Location & 0x3FFFFFFF) != 0)
        {
            ServerModule.Current.Server.LocationInfoRequest(player.Location, client, false);
            ServerModule.Current.Server.LocationExit(player.Location, client);
        }

        SendPlaceMessage(ControllerMessage.BaseExit, baseId, client);
        BaseDatabase.Get().ExitBase(baseId);
        player.Save();
        player.LaunchBase = player.Base;
        player.Base = 0;
        player.EnteredBase = 0;
    }

    public void LocationEnter(uint locationId, uint client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if ((player.Location & 0x3FFFFFFF) != 0 || (player.Base & 0x3FFFFFFF) == 0)
        {
            return;
        }

        if (BaseDatabase.Get().GetRoom(locationId) != null)
        {
            player.Location = locationId;
            BaseDatabase.Get().EnterLocation(client, locationId);
            SendPlaceMessage(ControllerMessage.LocationEnter, locationId, client);
        }
    }

    public void LocationExit(uint locationId, uint client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if ((player.Base & 0x3FFFFFFF) == 0 || (player.Location & 0x3FFFFFFF) == 0 || player.Location != locationId)
        {
            player.SendNullPacket();
            return;
        }

        SendPlaceMessage(ControllerMessage.LocationExit, locationId, client);
        BaseDatabase.Get().ExitLocation(client, locationId);
        player.Location = 0;
    }

    public void BaseInfoRequest(uint baseId, uint client, bool enter)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client) && (!enter || baseId == ServerModule.Current.Players[client].Base))
        {
            BaseDatabase.Get().BaseInfoRequest(client, baseId, enter);
        }
    }

    public void LocationInfoRequest(uint locationId, uint client, bool enter)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client) && (!enter || locationId == ServerModule.Current.Players[client].Location))
        {
            BaseDatabase.Get().LocationInfoRequest(client, locationId, enter);
        }
    }

    internal static void SendPlaceMessage(ControllerMessage message, uint place, uint client)
    {
        ControllerArguments data = new() { Id = place, Client = client };
        Controllers.SendToAll((int)message, data);
    }

    internal static bool MayOutfit(uint client)
    {
        return GameMode.IsSinglePlayer() || ServerModule.Current.Players[client].EnteredBase != 0;
    }
}
