using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Liberty.Files;
using Liberty.Game.Common.Ai;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Players;
using Liberty.Platform;
using static Liberty.Game.Server.ServerChat;
using Liberty.Files.Ini;

namespace Liberty.Game.Server.Space;

public class GameServer : IServer, IChatServer
{
    public bool Startup(ServerStartupInfo startup)
    {
        ServerModule.Current._startTime = 0.0;
        ServerModule.Current._gameClock.Start();
        GameRandom.Seed(unchecked((int)Environment.TickCount64));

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
            Log.Error("cannot load the client interface");
            return false;
        }

        LoadingProgress.Refresh();

        bool result = DataConfig.Startup(startup.IniPath, null, null);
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

        bool started = ServerModule.Current.Client.Startup((uint)startup.MaxPlayers, (uint)startup.Port);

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
        ServerModule.Current.Client.DispatchMessages();
    }

    public void ElapseTime(float seconds)
    {
        double delta = FrameClock.FixedFrameSeconds > 0
            ? seconds
            : ServerModule.Current._gameClock.ReadDeltaTime();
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

    public void Connect(string address, string? password)
    {
    }

    public void Disconnect(ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        if (ServerModule.Current.Players[client].Location.IsValid)
        {
            ServerModule.Current.Server.LocationInfoRequest(ServerModule.Current.Players[client].Location, client, false);
            ServerModule.Current.Server.LocationExit(ServerModule.Current.Players[client].Location, client);
        }
        if (ServerModule.Current.Players[client].Base.IsValid)
        {
            ServerModule.Current.Server.BaseInfoRequest(ServerModule.Current.Players[client].Base, client, false);
            ServerModule.Current.Server.BaseExit(ServerModule.Current.Players[client].Base, client);
        }

        ServerModule.Current.Players.Logout(client);
    }

    public void OnConnect(ClientId client)
    {
        ServerModule.Current.Client.SendMessageOfTheDay(client, ServerModule.Current.Players.GetMessageOfTheDay());
    }

    public void Login(LoginRequest request, ClientId client)
    {
        if (!GameMode.IsSinglePlayer() && ServerModule.Current.Players[client].Client != ClientId.None)
        {
            return;
        }

        LoginResponsePacket response = new();
        response.Result = ServerModule.Current.Players.Login(request, client);
        if (response.Result == LoginResponseCode.Accepted)
        {
            Controllers.SendToAll(new LoginMessage { Client = client });
        }

        ServerModule.Current.Client.SendLoginResponse(client, response);
    }

    public void RequestCharacterInfo(ClientId client, bool noCharacters)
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
        ServerModule.Current.Client.SendCharacterInfo(client, packet);
    }

    public void CharacterSkipAutosave(ClientId client)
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

    public void CharacterSelect(in CharacterId id, ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }
        if (!ServerModule.Current.Players[client].SelectCharacter(id, client))
        {
            CharacterSelectVerifiedPacket refused = new();
            ServerModule.Current.Client.SendCharacterSelectVerified(client, refused);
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
            ServerModule.Current.Client.SendSetReputation(player.GetClientId(), packet);
        }

        SystemEnterMessage selected = new();
        selected.System = ServerModule.Current.Players[client].System;
        selected.Client = client;
        Controllers.SendToAll(selected);

        CharacterSelectVerifiedPacket verified = new();
        verified.Vibe = (uint)packet.Vibe;
        verified.Accepted = true;
        ServerModule.Current.Client.SendCharacterSelectVerified(client, verified);

        ReputationGroupId affiliation = ReputationGroupId.None;
        int vibe = ServerModule.Current.Players[client].GetReputation();
        Reputation.Vibe.GetAffiliation(vibe, ref affiliation, false);
        ServerModule.Current.Client.SendShipAffiliation(client, ServerModule.Current.Players[client].Ship, affiliation);
    }

    public void CreateNewCharacter(NewCharacterRequest request, ClientId client)
    {
        bool created = ServerModule.Current.Players.CreateNewCharacter(request, client);
        RequestCharacterInfo(client, !created);
    }

    public void DestroyCharacter(in CharacterId id, ClientId client)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Players[client].DestroyCharacter(id, client);
            RequestCharacterInfo(client, false);
        }
    }

    public void SelectGameflowObject(uint @object, ClientId client)
    {
        if (!ServerModule.Current.Players[client].Base.IsValid || Universe.GetBase(ServerModule.Current.Players[client].Base) == null)
        {
            return;
        }

        GameflowObjectSelectedMessage arguments = new();
        arguments.Object = @object;
        arguments.Client = client;
        Controllers.SendToAll(arguments);
    }

    public void MissionResponse(uint id, OfferResponseType type, bool accept, ClientId client)
    {
        MissionResponseMessage response = new();
        response.Id = id;
        response.Type = type;
        response.Accepted = accept;
        response.Client = client;
        Controllers.SendToAll(response);
    }

    public void RtcDone(uint scene)
    {
        Controllers.SendToAll(new RtcDoneMessage { Scene = scene });
    }

    public void AbortMission(ClientId client)
    {
        Controllers.SendToAll(new AbortMissionMessage { Client = client });
    }

    public void SaveGame(in CharacterId id, string? description, ClientId client)
    {
        if (GameMode.IsSinglePlayer() && ServerModule.Current.Players.IsLoggedIn(client) && !ServerModule.Current.Players[client].Ship.IsValid)
        {
            ServerModule.Current.Players[client].SaveGame(id, description, StringId.None);
        }
    }

    public void MissionSaveB(ClientId client, StringId saveStringId)
    {
        if (GameMode.IsSinglePlayer() && ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Players[client].Save(saveStringId);
        }
    }

    public void RequestDifficultyScale(float scale, ClientId client)
    {
        if (GameMode.IsSinglePlayer() && ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Players[client].SetDifficultyScale(scale);
        }
    }

    public static double GetGameTime()
    {
        return ServerModule.Current._startTime + ServerModule.Current._elapsedTime;
    }

    public static void SaveGameTime(ISave save)
    {
        save.WriteHeader("Time");
        save.WriteFloat("seconds", (float)GetGameTime());
        Reputation.Save(save);
        Controllers.SendToAll(new SaveGameMessage { File = save.File });
    }

    public static void LoadGameTime(IniReader ini)
    {
        IniPosition state = IniPosition.Start;
        state = ini.Position;
        double seconds = 0.0;
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Time"))
            {
                ini.ReadValue();
                seconds = ini.GetFloat(0);
                break;
            }
        }
        ini.Position = state;

        ServerModule.Current._startTime = seconds;
        ServerModule.Current._gameClock.Start();

        Reputation.FreeFeelings();
        Reputation.LoadFeelings(ini);

        Controllers.SendToAll(new LoadGameMessage { Ini = ini });
    }

    internal const string GameName = "Liberty";

    internal static void ReadInitialWorld(string iniFile)
    {
        IniReader ini = new();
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
                    ServerModule.Current._initialWorld = ini.Value;
                    found = true;
                }
            }
        }
    }

    internal static void LoadInitialWorld()
    {
        string path = PlayerFiles.MakePath(DataFolder.Root, ServerModule.Current._initialWorld, null);

        IniReader ini = new();
        ini.Open(path);
        LoadGameTime(ini);
    }

    public virtual void SubmitChat(ChatId from, uint size, byte[]? rdl, ChatId recipient, SystemId? system)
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

        ClientId client = from.Client;
        PlayerData? player = null;
        RenderDisplayList list = new RenderDisplayList();
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            player = ServerModule.Current.Players[client];
            list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.PlayerName)));
            list.Nodes.Add(new RdlEntry(new TextNode(player.HasCharacter() ? player.GetCharacterName() : "<unnamed>", -1)));
        }
        else
        {
            list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.ConsoleSender)));
            list.Nodes.Add(new RdlEntry(new TextNode("CONSOLE", -1)));
        }
        list.Nodes.Add(new RdlEntry(new TextNode(": ", -1)));

        byte[] chatBuffer = ServerModule.Current._chatBuffer;
        BinaryRdlWriter writer = new();
        uint total = 0;
        if (!writer.WriteBuffer(list, chatBuffer, (uint)chatBuffer.Length, ref total))
        {
            Log.Notice("Failed to encode chat sender name.");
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
                Log.Notice("Failed to encode \"too big chat\" error message.");
                return;
            }
        }
        else
        {
            new ReadOnlySpan<byte>(rdl, 0, (int)size).CopyTo(new Span<byte>(chatBuffer, (int)total, (int)size));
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
            Log.Notice("Received message to unknown chat list. Ignoring.");
        }
    }

    public void SystemSwitchOutComplete(ObjectId ship, ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        ServerObject? @object = null;
        StarSystem? system = null;
        if (player.Base.IsValid || !player.Ship.IsValid || !ServerSpace.FindObject(ship, ref @object, ref system) ||
            system == null || @object.CommonSimpleObject().GetOwnerPlayer() != client)
        {
            return;
        }

        ServerShip jumping = (ServerShip)@object;
        ServerObject? gate = system.Find(jumping.JumpGate, ObjectTypeSet.Gates);
        Solar? solar = gate?.GetCommonObject() as Solar;
        if (solar == null)
        {
            return;
        }

        SystemId toSystem = solar.JumpSystem;
        IdString arrival = new();
        arrival.Id = solar.JumpDestinationObject.Value;

        StarSystem? destination = ServerSpace.FindStarSystem(toSystem);
        if (destination == null)
        {
            Log.Error("FATAL: Couldn't find gate destination system!");
            return;
        }

        ShipJumpedMessage jumped = new();
        jumped.System = system.GetId();
        jumped.Ship = ship;
        jumped.Gate = jumping.JumpGate;
        Controllers.SendToAll(jumped);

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
            Log.Error($"Couldn't find arrival gate {arrival.GetString()}.");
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
        enter.Gate = arrivalObject != null ? arrivalObject.GetId() : ObjectId.None;
        enter.Position = position;
        Controllers.SendToAll(enter);

        player.Save();
    }

    public void RequestCreateShip(ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if (player.CreatedShip.IsValid)
        {
            ServerModule.Current.Client.SendRequestCreateShipResponse(client, true, player.CreatedShip);
            return;
        }

        ObjectId id = ObjectId.None;
        bool valid = false;
        IdMaker? idMaker = IdMaker.GetInstance();
        if (idMaker != null)
        {
            id = idMaker.AllocateObjectId();
            valid = id.IsValid;
        }

        player.CreatedShip = id;
        ServerModule.Current.Client.SendRequestCreateShipResponse(client, valid, id);
    }

    public void LaunchComplete(ObjectId from, ObjectId ship, ClientId client)
    {
        ServerObject? @object = OwnShip(client, ship);
        if (@object != null)
        {
            @object.ReportLaunchComplete(from);
        }
    }

    public void JumpInComplete(ObjectId ship, ClientId client)
    {
        ServerObject? @object = OwnShip(client, ship);
        if (@object?.StarSystem is StarSystem system)
        {
            @object.ReportJumpInComplete(system.GetId());
        }
    }

    public void PlayerLaunch(ObjectId ship, ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if (player.Ship.IsValid || !player.CreatedShip.IsValid || ship != player.CreatedShip)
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

        PlayerLaunchMessage launchMessage = new();
        launchMessage.Client = client;
        Controllers.SendToAll(launchMessage);

        NewShipInfo create = new();
        create.Info.ArchetypeId = player.GetShipArchetype();
        create.Info.GroupId = ServerModule.Current.Players.GetGroupId(client);

        Archetype.Ship archetype = Archetype.RequireShip(create.Info.ArchetypeId);
        archetype.Load();

        Vector mount = new Vector(0.0f, 0.0f, 0.0f);
        Hierarchy.ArchetypeHardpointPosition(archetype.EngineArchetype, "HpMount", ref mount);

        ObjectId dockObject = ObjectId.None;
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
        ServerModule.Current.Client.SendLaunch(client, launch);

        if (!GameMode.IsSinglePlayer())
        {
            ServerModule.Current.Client.SendShipGroup(client, ship, create.Info.GroupId);

            ReputationGroupId affiliation = ReputationGroupId.None;
            int reputation = player.ReputationId;
            Reputation.Vibe.GetAffiliation(reputation, ref affiliation, false);
            ServerModule.Current.Client.SendShipAffiliation(client, ship, affiliation);
        }

        create.Info.Velocity = new Vector(0.0f, 0.0f, 0.0f);
        create.Info.Id = ship;
        create.Info.OwnerPlayer = client;
        create.Info.AngularVelocity = new Vector(0.0f, 0.0f, 0.0f);
        create.Info.Vibe = player.ReputationId;
        create.Info.Costume = player.CommCostume;
        create.Info.VoiceId = NicknameId.Create(player.Voice);
        create.Info.HitPoints = FloatToInt(player.GetRelativeHealth() * archetype.HitPoints);
        create.Info.Equipment.CopyFrom(new EquipmentItemVector(player.EquipmentDescriptionList));
        create.Info.CollisionGroups.Clear();
        create.Info.CollisionGroups.AddRange(player.GetCollisionGroups());

        uint rank = 0;
        Reputation.Vibe.GetRank(create.Info.Vibe, ref rank);
        create.Info.Rank = rank;

        ServerShip newShip = system.CreateShip(create);
        archetype.Release();

        if (dockObject != ObjectId.None)
        {
            newShip.SetLaunchInvulnerable();
        }
        TestHooks.RaiseShipLaunched(create.Info.Id);

        if (GameMode.IsSinglePlayer())
        {
            newShip.CommonShip().BeamObject(create.Info.Position, new Matrix3(create.Info.Orientation), false);
        }

        player.Ship = create.Info.Id;

        PlayerLaunchedMessage launched = new();
        launched.Client = client;
        launched.System = system.GetId();
        launched.DockObject = dockObject;
        launched.DockIndex = dockIndex;
        Controllers.SendToAll(launched);
    }

    public void Dock(BaseId @base, ClientId client)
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

        StarSystem from = @object.RequiredSystem;
        from.QueueDock(@object, null, @base, true);
        if (universeBase.GetSystem() == ServerModule.Current.Players[client].System)
        {
            return;
        }

        from.Update(0.2f);
        ServerModule.Current.Players[client].FlushVisits();

        SystemExitMessage exit = new();
        exit.System = from.GetId();
        exit.Client = client;
        exit.ToSystem = universeBase.GetSystem();
        Controllers.SendToAll(exit);

        ServerModule.Current.Players[client].System = exit.ToSystem;

        SystemEnterMessage enter = new();
        enter.System = exit.ToSystem;
        enter.Client = client;
        enter.FromSystem = from.GetId();
        enter.Gate = ObjectId.None;
        Controllers.SendToAll(enter);
    }

    public void UpdateObject(ObjectUpdateInfo update, ClientId client)
    {
        if (GameMode.IsSinglePlayer())
        {
            return;
        }

        StarSystem? system = ServerSpace.FindObjectSystem(update.ObjectId);
        if (system != null && ServerModule.Current.Players.IsLoggedInShipOwner(client, update.ObjectId) && ServerModule.Current.Players[client].CheckPosition(update.Position))
        {
            system.UpdateObject(update, client);
        }
    }

    public void MunitionCollision(MunitionCollisionInfo collision, ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if (!player.Ship.IsValid || player.GetRelativeHealth() <= 0.0001)
        {
            return;
        }
        if (!GameMode.IsSinglePlayer() && collision.Attacker != player.Ship && collision.Target != player.Ship)
        {
            return;
        }

        StarSystem? system = ServerSpace.FindObjectSystem(collision.Target);
        if (system != null)
        {
            system.MunitionCollision(collision);
        }
    }

    public void ObjectCollision(in ObjectCollisionInfo collision, ClientId client)
    {
        if (!GameMode.IsSinglePlayer() && !ServerModule.Current.Players.IsLoggedInShipOwner(client, collision.Target))
        {
            return;
        }

        ServerObject? @object = null;
        StarSystem? system = null;
        if (ServerSpace.FindObject(collision.Target, ref @object, ref system) && system != null)
        {
            system.ObjectCollision(collision, @object);
        }
    }

    public void BadlandsCollision(in BadlandsCollisionInfo collision, ClientId client)
    {
        if (!GameMode.IsSinglePlayer() && !ServerModule.Current.Players.IsLoggedInShipOwner(client, collision.Object))
        {
            return;
        }

        StarSystem? system = ServerSpace.FindObjectSystem(collision.Object);
        if (system != null)
        {
            system.BadlandsCollision(collision);
        }
    }

    public void MineAsteroid(SystemId systemId, in Vector position, ArchetypeId crateId, ArchetypeId lootId, uint count)
    {
        StarSystem? system = ServerSpace.FindStarSystem(systemId);
        if (system != null)
        {
            system.SpawnLoot(position, crateId, lootId, count);
        }
    }

    public void Hail(ObjectId ship, ObjectId target, ClientId client)
    {
        if (OwnShip(client, ship)?.StarSystem is StarSystem system)
        {
            HailMessage message = new();
            message.Ship = ship;
            message.Target = target;
            message.System = system.GetId();
            Controllers.SendToAll(message);
        }
    }

    public void CommComplete(ObjectId sender, ObjectId receiver, uint line, CommResult result)
    {
        if (!GameMode.IsSinglePlayer())
        {
            return;
        }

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
        message.Result = result;
        Controllers.SendToAll(message);
    }

    public void RequestEvent(ShipRequest type, ObjectId ship, ObjectId target, ObjectId nextRing, bool noTimeout, ClientId client)
    {
        ServerObject? @object = OwnShip(client, ship);
        if (@object?.StarSystem != null)
        {
            @object.RequestEvent(type, target, nextRing, noTimeout, null);
        }
    }

    public void RequestCancel(ShipRequest type, ObjectId ship, ObjectId target, ClientId client)
    {
        ServerObject? @object = OwnShip(client, ship);
        if (@object?.StarSystem != null)
        {
            @object.RequestCancel(type, target);
        }
    }

    public void ActivateEquipment(ClientId client, ActivateEquipmentRequest request)
    {
        ServerObject? ship = OwnLiveShip(client, request.Ship);
        if (ship != null)
        {
            ship.ToggleItem(request.Id, request.Activate, client);
        }
    }

    public void ActivateCruise(ClientId client, ActivateCruiseRequest request)
    {
        ServerObject? ship = OwnLiveShip(client, request.Ship);
        if (ship != null)
        {
            ship.ToggleCruise(request.Activate, request.Disrupted, client);
        }
    }

    public void ActivateThrusters(ClientId client, ActivateThrustersRequest request)
    {
        ServerObject? ship = OwnLiveShip(client, request.Ship);
        if (ship != null)
        {
            ship.ToggleThrusters(request.Activate, client);
        }
    }

    public void GoTradelane(ClientId client, GoTradelaneRequest request)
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

    public void StopTradelane(ClientId client, ObjectId ship, ObjectId firstRing, ObjectId secondRing)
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

    public void TractorObjects(ClientId client, TractorRequest request)
    {
        ServerObject? ship = OwnLiveShip(client, request.Ship);
        if (ship == null)
        {
            return;
        }

        List<SpaceObject> objects = [];
        foreach (ObjectId id in request.Objects)
        {
            ServerObject? target = ServerSpace.FindGameObject(id);
            if (target != null)
            {
                objects.Add(target);
            }
        }
        ship.TractorObjects(request.Tractor, objects, client);
    }

    public void SetTarget(ClientId client, SetTargetRequest request)
    {
        ServerObject? ship = LiveShip(request.Ship);
        if (ship == null)
        {
            return;
        }
        ObjectId owner = ship.GetCommonObject() is Projectile projectile ? projectile.GetOwner() : request.Ship;
        if (!ServerModule.Current.Players.IsLoggedInShipOwner(client, owner))
        {
            return;
        }

        if (request.Slot == SubObjectIds.None)
        {
            ship.SetTarget(ServerSpace.FindGameObject(request.Target), request.SubObjectId, client);
        }
        else
        {
            ship.SetGunTarget(request.Slot, ServerSpace.FindGameObject(request.Target), request.SubObjectId, client);
        }
    }

    public void JettisonCargo(ClientId client, JettisonCargoRequest request)
    {
        ServerObject? ship = OwnLiveShip(client, request.Ship);
        if (ship != null)
        {
            ServerModule.Current.Players[client].TerminateTrade();
            ship.JettisonCargo(request.Slot, request.Count, client);
        }
    }

    public void FireWeapon(ClientId client, FireWeaponRequest request)
    {
        ServerObject? ship = OwnLiveShip(client, request.Object);
        if (ship != null)
        {
            ServerModule.Current.Players[client].TerminateTrade();
            ship.FireWeapons(CollectionsMarshal.AsSpan(request.HardpointIds), (uint)request.HardpointIds.Count, request.Target, client);
        }
    }

    public void RequestUseItem(in UseItemRequest request, ClientId client)
    {
        ServerObject? ship = OwnLiveShip(client, request.Ship);
        if (ship != null && ship.UseItem(request.Id, request.Count, client) == ObjectResult.Ok)
        {
            ServerModule.Current.Players[client].TerminateTrade();
        }
    }

    public void RequestInvincibility(ObjectId ship, bool enable, InvincibilityReason reason, ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client) || ServerModule.Current.Players[client].Ship != ship)
        {
            return;
        }

        Invulnerability invulnerability = default;
        invulnerability.Id = reason;
        invulnerability.Invulnerable = enable;
        invulnerability.PlayerProof = enable;
        invulnerability.MaxHitPointsLoss = enable ? 0.0f : 1.0f;

        if (enable)
        {
            if (reason == InvincibilityReason.Docking)
            {
                StarSystem? system = ServerSpace.FindStarSystem(ServerModule.Current.Players[client].System);
                if (system == null)
                {
                    return;
                }

                List<SpaceObject> docks = new();
                system.FindDocking(docks, BaseId.None);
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
            else if (reason != InvincibilityReason.CutScene)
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

    public void SetManeuver(ClientId client, in SetManeuverRequest request)
    {
        if (!ServerModule.Current.Players.IsLoggedInShipOwner(client, request.Target))
        {
            return;
        }

        ServerObject? @object = ServerSpace.FindGameObject(request.Ship);
        EquippedObject? equippedObject = @object?.GetCommonObject() as EquippedObject;
        if (equippedObject == null)
        {
            return;
        }

        BehaviorManager? behavior = equippedObject.GetBehaviorInterface();
        if (behavior != null)
        {
            behavior.Receive(new ManeuverEvent { Maneuver = request.Maneuver });
        }

        if (GameMode.IsSinglePlayer())
        {
            ManeuverMessage maneuver = new();
            maneuver.Ship = request.Ship;
            maneuver.Maneuver = request.Maneuver;
            maneuver.Client = client;
            Controllers.SendToAll(maneuver);
        }
    }

    public void SetWeaponGroup(ClientId client, string groups)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Players[client].WeaponGroups = groups;
        }
    }

    public void SetVisitedState(ClientId client, List<VisitEntry> visits)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        foreach (VisitEntry visit in visits)
        {
            ServerModule.Current.Players[client].SetVisit(visit.Id, visit.Visit);
        }
    }

    public void RequestBestPath(ClientId client, BestPath request)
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
        Controllers.SendToAll(message);
    }

    public void RequestPlayerStats(ClientId client)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            Controllers.SendToAll(new PlayerStatsMessage { Client = client });
        }
    }

    public void PopUpDialog(ClientId client, DialogButton button)
    {
        PopUpDialogMessage message = new();
        message.Client = client;
        message.Button = button;
        Controllers.SendToAll(message);
    }

    public void RequestGroupPositions(ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        List<GroupPosition> positions = new();
        PlayerGroup? group = ServerModule.Current.Players[client].Group;
        if (group != null)
        {
            int count = (int)group.GetMemberCount();
            for (int memberIndex = 0; memberIndex < count; memberIndex++)
            {
                ClientId member = group.GetMember(memberIndex);
                if (member == client)
                {
                    continue;
                }

                PlayerData player = ServerModule.Current.Players[member];
                GroupPosition position = new();
                position.System = player.System;
                position.Reputation = player.ReputationId;
                if (player.Ship != ObjectId.None)
                {
                    StarSystem? system = ServerSpace.FindStarSystem(player.System);
                    ServerObject? @object = system != null ? system.Find(player.Ship, ObjectTypeSet.Ships) : null;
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

        ServerModule.Current.Client.SendRequestGroupPositions(client, positions);
    }

    public void SetMissionLog(ClientId client, MissionLogData log)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Players[client].SetMissionLog(log);
        }
    }

    public void SetInterfaceState(ClientId client, InterfaceState state)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Players[client].InterfaceState = state;
        }
    }

    public void RequestRankLevel(ClientId client)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            ServerModule.Current.Client.SendRequestRankLevel(client, GameMode.IsSinglePlayer() ? ServerModule.Current.Players[client].GetRank() : -1);
        }
    }

    public void ScanCargo(ObjectId scanner, ObjectId target, ClientId client)
    {
        if (OwnShip(client, scanner) == null)
        {
            return;
        }

        ScanCargoMessage message = new();
        message.Scanner = scanner;
        message.Target = target;
        Controllers.SendToAll(message);
    }

    public void InitiateTrade(ClientId client, ClientId target)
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
            ServerModule.Current.Client.PlayerTerminateTrade(client, TradeResult.Busy);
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

        StopTradeRequest(target, target);
        ServerModule.Current.Client.PlayerInitiateTrade(client, ServerModule.Current.Players[target].Ship);
        ServerModule.Current.Client.PlayerInitiateTrade(target, ServerModule.Current.Players[client].Ship);
    }

    public void TerminateTrade(ClientId client, TradeResult result)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerTradeOffer? offer = ServerModule.Current.Players[client].TradeOffer;
        if (offer != null)
        {
            ServerModule.Current.Players[client].TradeOffer = null;

            ClientId partner = offer.GetTargetPlayerId();
            PlayerTradeOffer? other = partner != ClientId.None ? offer.TargetOffer : null;
            if (other != null)
            {
                ServerModule.Current.Players[partner].TradeOffer = null;
                other.Delete();
                ServerModule.Current.Client.PlayerTerminateTrade(partner, result);
            }
            offer.Delete();
        }
        ServerModule.Current.Client.PlayerTerminateTrade(client, result);
    }

    public void AcceptTrade(ClientId client, bool accept)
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

        offer.Accepted = accept;

        PlayerData player = ServerModule.Current.Players[client];
        PlayerData partner = ServerModule.Current.Players[offer.GetTargetPlayerId()];
        ServerModule.Current.Client.PlayerAcceptTrade(offer.GetTargetPlayerId(), player.Ship, accept);

        PlayerTradeOffer other = partner.TradeOffer ?? throw new InvalidOperationException("The player is not trading.");
        if (!other.Accepted || !offer.Accepted)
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

        if (!HasOffered(player, offer) || !HasOffered(partner, other))
        {
            TerminateTrade(client, TradeResult.Missing);
            return;
        }

        int offered = FloatToInt(offer.GetEquipment().GetCargoSpaceOccupied());
        int received = FloatToInt(other.GetEquipment().GetCargoSpaceOccupied());
        int capacity = FloatToInt(Archetype.RequireShip(player.GetShipArchetype()).HoldSize);
        int playerSpace = FloatToInt(capacity - player.EquipmentDescriptionList.GetCargoSpaceOccupied()) - received + offered;
        int partnerCapacity = FloatToInt(Archetype.RequireShip(partner.GetShipArchetype()).HoldSize);
        int partnerSpace = FloatToInt(partnerCapacity - partner.EquipmentDescriptionList.GetCargoSpaceOccupied()) - offered +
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

        ServerShip playerShip = RequireShip(ship);
        ServerShip otherShip = RequireShip(partnerShip);
        playerShip.CommonShip().SyncCargo(player.EquipmentDescriptionList);
        otherShip.CommonShip().SyncCargo(partner.EquipmentDescriptionList);

        StarSystem system = playerShip.RequiredSystem;
        system.SendCargo(playerShip);
        system.SendCargo(otherShip);
        TerminateTrade(client, TradeResult.Done);
    }

    public void SetTradeMoney(ClientId client, uint money)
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

        if (offer.TargetOffer is { } targetOffer)
        {
            targetOffer.Accepted = false;
        }
        offer.SetMoneyOffered(money);
        offer.Accepted = false;
        ServerModule.Current.Client.PlayerSetTradeMoney(client, ServerModule.Current.Players[client].Ship, money);
        ServerModule.Current.Client.PlayerSetTradeMoney(offer.GetTargetPlayerId(), ServerModule.Current.Players[client].Ship, money);
    }

    public void AddTradeEquipment(ClientId client, EquipmentItem item)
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

        if (offer.TargetOffer is { } targetOffer)
        {
            targetOffer.Accepted = false;
        }
        offer.Equipment.AddEquipmentItem(item, GoodList.IsCombinable(item.GetArchetypeId()));
        offer.Accepted = false;
        ServerModule.Current.Client.PlayerAddTradeEquipment(client, ServerModule.Current.Players[client].Ship, item);
        ServerModule.Current.Client.PlayerAddTradeEquipment(offer.GetTargetPlayerId(), ServerModule.Current.Players[client].Ship, item);
    }

    public void RemoveTradeEquipment(ClientId client, EquipmentItem item)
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

        if (offer.TargetOffer is { } targetOffer)
        {
            targetOffer.Accepted = false;
        }

        EquipmentItem? cargo = offer.Equipment.FindMatchingCargo(item.GetArchetypeId(), item.GetCount(), item.GetStatus());
        if (cargo != null)
        {
            offer.Equipment.RemoveEquipmentItem(cargo.GetId(), item.GetCount());
        }
        offer.Accepted = false;
        ServerModule.Current.Client.PlayerRemoveTradeEquipment(client, ServerModule.Current.Players[client].Ship, item);
        ServerModule.Current.Client.PlayerRemoveTradeEquipment(offer.GetTargetPlayerId(), ServerModule.Current.Players[client].Ship, item);
    }

    public void RequestTrade(ClientId client, ClientId target)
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

    public void StopTradeRequest(ClientId client, ClientId requester)
    {
        if (ServerModule.Current.Players.IsLoggedIn(requester) && (requester == client || ServerModule.Current.Players[requester].TradePartner == client))
        {
            ServerModule.Current.Client.PlayerTerminateTrade(requester, TradeResult.Stopped);
            ServerModule.Current.Players[requester].StopTradeRequest(true);
        }
    }

    private static ServerShip RequireShip(ServerObject? @object)
    {
        return (ServerShip)(@object ?? throw new InvalidOperationException("A trading player has no ship."));
    }

    internal static ServerObject? LiveShip(ObjectId id)
    {
        ServerObject? @object = ServerSpace.FindGameObject(id);
        return @object != null && !@object.IsDead() ? @object : null;
    }

    private static ServerObject? OwnShip(ClientId client, ObjectId id)
    {
        return ServerModule.Current.Players.IsLoggedInShipOwner(client, id) ? ServerSpace.FindGameObject(id) : null;
    }

    private static ServerObject? OwnLiveShip(ClientId client, ObjectId id)
    {
        return ServerModule.Current.Players.IsLoggedInShipOwner(client, id) ? LiveShip(id) : null;
    }

    internal static bool HasOffered(PlayerData player, PlayerTradeOffer offer)
    {
        EquipmentItemList items = player.EquipmentDescriptionList.Clone();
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

    internal static void HandOver(PlayerData from, PlayerData receiver, PlayerTradeOffer offer)
    {
        foreach (EquipmentItem item in offer.GetEquipment().Equip)
        {
            from.RemoveCargo(item.GetArchetypeId(), item.GetCount(), item.GetStatus(), true);
            receiver.AddCargo(item.GetArchetypeId(), item.GetCount(), item.GetStatus(), false, true);
        }
    }

    public void RequestShipArchetype(ArchetypeId archetypeId, ClientId client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].SetShipArchetype(archetypeId);
        }
    }

    public void RequestHullStatus(float status, ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client) || !MayOutfit(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if (player.Base.IsValid)
        {
            player.SetHullStatus(status < 0.0f ? 0.0f : status, true);
        }
    }

    public void RequestCollisionGroups(List<CollisionGroupState> groups, ClientId client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].SetCollisionGroups(groups);
        }
    }

    public void RequestEquipment(EquipmentItemList equipment, ClientId client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].SetEquipment(equipment);
        }
    }

    public void RequestAddItem(ArchetypeId archetypeId, string? hardpoint, int count, float status, bool mounted, ClientId client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].AddItem(archetypeId, new CacheString(hardpoint), count, status, mounted, false, true);
        }
    }

    public void RequestRemoveItem(ushort slotId, int count, ClientId client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].RemoveItem(slotId, count, false);
        }
    }

    public void RequestModifyItem(ushort slotId, string? hardpoint, int count, float status, bool mounted, ClientId client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].ModifyItem(slotId, new CacheString(hardpoint), count, status, mounted);
        }
    }

    public void RequestSetCash(int cash, ClientId client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].SetMoney(cash);
        }
    }

    public void RequestChangeCash(int delta, ClientId client)
    {
        if (MayOutfit(client))
        {
            ServerModule.Current.Players[client].AdjustCash(delta, false);
        }
    }

    public void BaseEnter(BaseId baseId, ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if (player.EnteredBase.IsValid)
        {
            return;
        }

        Universe.Base? @base = Universe.GetBase(baseId);
        if (@base == null)
        {
            return;
        }

        BaseId lastBase = player.LaunchBase;
        if (lastBase != BaseId.None && baseId != BaseId.None && lastBase != baseId)
        {
            SystemId lastSystem = player.System;
            SystemId system = @base.GetSystem();

            SystemExitMessage exit = new() { System = lastSystem, ToSystem = system, Client = client };
            Controllers.SendToAll(exit);

            player.System = system;

            SystemEnterMessage enter = new();
            enter.System = system;
            enter.FromSystem = lastSystem;
            enter.Client = client;
            Controllers.SendToAll(enter);
        }

        player.Base = baseId;
        player.LastBase = baseId;
        player.EnteredBase = baseId;
        BaseDatabase.Get().EnterBase(baseId);
        Controllers.SendToAll(new BaseEnterMessage { Base = baseId, Client = client });

        if (!GameMode.IsSinglePlayer())
        {
            player.UpdateWorth();
            player.StoreLandingEquipment();
        }
    }

    public void BaseExit(BaseId baseId, ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        BaseId @base = player.EnteredBase;
        if (!@base.IsValid || baseId != @base)
        {
            player.SendNullPacket();
            return;
        }

        if (player.Location.IsValid)
        {
            ServerModule.Current.Server.LocationInfoRequest(player.Location, client, false);
            ServerModule.Current.Server.LocationExit(player.Location, client);
        }

        Controllers.SendToAll(new BaseExitMessage { Base = baseId, Client = client });
        BaseDatabase.Get().ExitBase(baseId);
        player.Save();
        player.LaunchBase = player.Base;
        player.Base = BaseId.None;
        player.EnteredBase = BaseId.None;
    }

    public void LocationEnter(RoomId locationId, ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if (player.Location.IsValid || !player.Base.IsValid)
        {
            return;
        }

        if (BaseDatabase.Get().GetRoom(locationId) != null)
        {
            player.Location = locationId;
            BaseDatabase.Get().EnterLocation(client, locationId);
            Controllers.SendToAll(new LocationEnterMessage { Location = locationId, Client = client });
        }
    }

    public void LocationExit(RoomId locationId, ClientId client)
    {
        if (!ServerModule.Current.Players.IsLoggedIn(client))
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client];
        if (!player.Base.IsValid || !player.Location.IsValid || player.Location != locationId)
        {
            player.SendNullPacket();
            return;
        }

        Controllers.SendToAll(new LocationExitMessage { Location = locationId, Client = client });
        BaseDatabase.Get().ExitLocation(client, locationId);
        player.Location = RoomId.None;
    }

    public void BaseInfoRequest(BaseId baseId, ClientId client, bool enter)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client) && (!enter || baseId == ServerModule.Current.Players[client].Base))
        {
            BaseDatabase.Get().BaseInfoRequest(client, baseId, enter);
        }
    }

    public void LocationInfoRequest(RoomId locationId, ClientId client, bool enter)
    {
        if (ServerModule.Current.Players.IsLoggedIn(client) && (!enter || locationId == ServerModule.Current.Players[client].Location))
        {
            BaseDatabase.Get().LocationInfoRequest(client, locationId, enter);
        }
    }

    internal static bool MayOutfit(ClientId client)
    {
        return GameMode.IsSinglePlayer() || ServerModule.Current.Players[client].EnteredBase != BaseId.None;
    }
}
