using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Directives;
using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Personalities;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Content.Space;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;
using static System.FormattableString;

namespace Liberty.Game.Content.Missions;

public class Mission : ContentObject
{
    public virtual SystemId GetMissionSystem()
    {
        return SystemId.None;
    }

    public virtual ConnectionType GetJumpPref()
    {
        return ConnectionType.Any;
    }

    public virtual bool FailOnShipLost()
    {
        return true;
    }

    public virtual void OnShipSystemEnter(ShipSystemEnterMessage message)
    {
    }

    public uint Id;
    public ContentPlayer? OwnerPlayer;

    public ContentPlayer RequiredOwnerPlayer => OwnerPlayer ?? throw new InvalidOperationException("The mission has no owner player.");

    public PlayerShip OwnerShip => RequiredOwnerPlayer.RequiredShip;

    public SystemInfo OwnerSystem => RequiredOwnerPlayer.RequiredSystem;

    public ClientId OwnerClient;
    public int Reward;
    public float HeartbeatSeconds;
    public bool AtSavePoint;
    public bool Ended;
    public List<MissionOwnedObject> Jumpers = new();
    public SystemId JumpSystem;
    public ObjectId JumpGate;
    public bool JumpersWaiting;
    public float JumpInTimer;
    public SortedDictionary<ClientId, MissionPlayer> Players = new();
    public FormattedText MissionTitle = new();
    public FormattedText MissionOffer = new();
    public MissionKind MissionType;
    public bool Destroyed;
    public float ResendTimer;
    public List<MissionStoredEncounter> StoredEncounters = new();
    public List<MissionRandomEncounter> RandomEncounters = new();
    public SortedDictionary<ObjectId, NpcShip> NpcShips = new();
    public List<MissionFormation> Formations = new();
    public List<MissionSolar> Solars = new();
    public List<MissionLoot> Loots = new();
    public List<ClientId> DockedClients = new();
    public LabelObjects LabelObjects = new();
    public SortedDictionary<uint, DirectiveList> ObjectLists = new();
    public SortedDictionary<uint, List<MetaBehaviorDefinition>> MetaBehaviors = new();
    public List<MissionFormation> StoredFormations = new();
    public List<string> StoredSolars = new();
    public List<string> MarkedObjects = new();
    public List<MissionInvulnerable> Invulnerables = new();
    public List<string> DecloakedObjects = new();
    public List<MissionVibe> Vibes = new();
    public VectorSet<int> VibeGroups = new();
    public SortedDictionary<uint, SpaceNpc> Npcs = new();
    public SortedDictionary<uint, NpcShipArchetype> NpcShipArchetypes = new();
    public const int JumpInDelay = 3;

    public Mission(uint id)
    {
        this.Id = id;
        OwnerPlayer = null;
        OwnerClient = ClientId.None;
        Reward = 0;
        HeartbeatSeconds = HeartbeatInterval;
        AtSavePoint = false;
        Ended = false;
        JumpSystem = SystemId.None;
        JumpGate = ObjectId.None;
        JumpersWaiting = false;
        JumpInTimer = JumpInNotCounting;
        MissionType = MissionKind.Story;
        Destroyed = false;
        ResendTimer = 0.0f;

        Controllers.SetHeartbeatInterval(this.Id, HeartbeatInterval);
    }

    protected override void Destruct()
    {
        RandomEncounters.Clear();

        for (MissionPlayer? player = FirstPlayer(); player != null; player = FirstPlayer())
        {
            RemovePlayerId(player.Id);
        }

        foreach (MissionOwnedObject owned in Jumpers)
        {
            if (owned.Object != null && owned.FollowStage != MissionFollowStage.NotJumping)
            {
                owned.Object.Delete();
                owned.Object = null;
                owned.FollowStage = MissionFollowStage.NotJumping;
            }
        }

        foreach (MissionFormation formation in StoredFormations)
        {
            formation.Delete();
        }
        foreach (KeyValuePair<uint, List<MetaBehaviorDefinition>> behaviors in MetaBehaviors)
        {
            behaviors.Value.Clear();
        }
        foreach (KeyValuePair<uint, DirectiveList> objects in ObjectLists)
        {
            objects.Value.Clear();
        }
        foreach (MissionSolar solar in Solars)
        {
            solar.Delete();
        }
        foreach (MissionFormation formation in Formations)
        {
            formation.Delete();
        }
        foreach (MissionStoredEncounter encounter in StoredEncounters)
        {
            encounter.Delete();
        }
        MissionOffer.Delete();
        MissionTitle.Delete();

        base.Destruct();
    }

    public override void HandleMessage(ControllerMessage message)
    {
        if (Destroyed)
        {
            return;
        }

        if (!Ended)
        {
            OnMessage(message);
        }
        if (Ended)
        {
            Controllers.Destroy(Id);
            Destroyed = true;
        }
    }

    public virtual void OnMessage(ControllerMessage message)
    {
        if (ContentPlayer.Find(OwnerClient) == null)
        {
            return;
        }

        if (message is not (LogoutMessage or GroupMemberRemovedMessage))
        {
            UpdateWings(message);
        }

        switch (message)
        {
        case GroupMemberAddedMessage joined:
        {
            ClientId client = joined.Client;
            if (ContentPlayer.Find(OwnerClient) != null && RequiredOwnerPlayer.IsGroupMember(client))
            {
                ContentPlayer.Require(client).SetMission(Id, OwnerClient, false, StringId.None);
            }
            break;
        }

        case ClientMessage gone and (LogoutMessage or GroupMemberRemovedMessage):
        {
            ClientId client = gone.Client;
            RemovePlayerId(client);
            EraseClient(DockedClients, client);
            OnPlayerLeft(client);
            break;
        }

        case WriteSaveMessage saveData:
        {
            if (ContentPlayer.Find(OwnerClient) != null && saveData.Client == OwnerClient && GameApi.SinglePlayer() && !AtSavePoint)
            {
                if (RequiredOwnerPlayer.Ship != null)
                {
                    StoreObjects();
                }
                Save(saveData.File);
                SaveRandomEncounters(saveData.File);
            }
            break;
        }

        case CharacterLoadedMessage loadData:
        {
            if (ContentPlayer.Find(OwnerClient) != null && loadData.Client == OwnerClient)
            {
                IniFileReader.State state = new();
                loadData.Ini.GetState(state);
                loadData.Ini.Reset();
                Load(loadData.Ini);
                loadData.Ini.SetState(state);
            }
            break;
        }

        case PlayerLaunchMessage launch:
            if (GameApi.SinglePlayer() && launch.Client == OwnerClient)
            {
                foreach (string name in StoredSolars)
                {
                    SpawnSolar(name, null);
                }
                StoredSolars.Clear();
            }
            break;

        case HeartbeatMessage heartbeat:
            UpdateJumpers(heartbeat.Seconds);
            break;

        case ShipJumpedMessage jumped:
            OnJumpGate(jumped.Ship);
            break;

        case JumpInCompleteMessage:
            if (JumpersWaiting)
            {
                JumpInTimer = 0.0f;
            }
            break;

        case DockedMessage docked:
        {
            ContentPlayer? player = ContentPlayer.FindByShip(docked.Ship);
            if (player != null)
            {
                DockedClients.Add(player.GetClient());
            }
            break;
        }

        case PlayerLaunchedMessage launched:
        {
            EraseClient(DockedClients, launched.Client);
            OnLaunch(launched);
            break;
        }

        case AbortMissionMessage abort:
            if (abort.Client == OwnerClient && ContentPlayer.Find(OwnerClient) != null &&
                RequiredOwnerPlayer.GetMission() == Id)
            {
                Fail();
            }
            break;

        case ShipDestroyedMessage destroyed:
            if (GameApi.SinglePlayer() && destroyed.Client == OwnerClient)
            {
                StoreObjects();
            }
            break;

        case SystemEnterMessage enter:
            OnPlayerJumped(enter);
            break;

        case ObjectDestroyedMessage destroyed:
            OnObjectDestroyed(destroyed);
            break;

        case ShipTargetMessage:
            Fail();
            break;

        case NpcCreatedMessage created:
            OnNpcCreated(created.Ship);
            break;

        case NewLeaderMessage newLeader:
            OnNewLeader(newLeader.Ships);
            break;
        }

        if (ContentPlayer.Find(OwnerClient) != null && RequiredOwnerPlayer.GetMission() == Id)
        {
            UpdateObjectiveResend(message);
        }
    }

    public void OnPlayerLeft(ClientId client)
    {
        if (OwnerClient == client)
        {
            MissionPlayer? player = FirstPlayer();
            SetClient(player != null ? player.Id : ClientId.None);
        }

        if (OwnerPlayer == null)
        {
            Ended = true;
        }
    }

    public void OnLaunch(PlayerLaunchedMessage message)
    {
        if (message.Client != OwnerClient || !GameApi.SinglePlayer())
        {
            return;
        }

        bool keepHitPoints = true;
        if (message.DockObject.IsValid)
        {
            ObjectType type = ObjectType.None;
            SpaceObjects.GetType(message.DockObject, ref type);
            if (type is ObjectType.DockingRing or ObjectType.Station)
            {
                keepHitPoints = false;
            }
        }
        RestoreObjects(keepHitPoints);
        ApplyVibes();
    }

    public void OnObjectDestroyed(ObjectDestroyedMessage message)
    {
        NpcShip? npc = FindShip(message.Object);
        if (npc != null)
        {
            MissionShip? record = FindMissionShip(npc.Nickname);
            if (record != null)
            {
                record.Jumper = record.OriginalJumpFlag;
            }
        }

        RemoveOwnedShip(message.Object);
        RemoveFromGroups(message.Object);

        if (GameApi.SinglePlayer() && ContentPlayer.Find(OwnerClient) != null)
        {
            SystemInfo? system = RequiredOwnerPlayer.GetSystem();
            if (system != null)
            {
                system.RemoveSolar(message.Object);
            }
        }

        ObjectId shipKey = message.Object;
        bool shipFound = NpcShips.TryGetValue(shipKey, out NpcShip? shipValue);
        if (shipFound)
        {
            if (!message.System.IsValid && shipValue != null)
            {
                shipValue.Delete();
            }
            NpcShips.Remove(shipKey);
        }
        else if (FindSolar(message.Object) is MissionSolar solar)
        {
            solar.State = MissionSolarState.Destroyed;
            solar.Id = ObjectId.None;
        }
        else if (FindLoot(message.Object) is MissionLoot loot)
        {
            loot.Id = ObjectId.None;
        }

        LabelObjects.Remove(message.Object);

        if (IsDockedClient(message.OwnerPlayer) || ContentPlayer.Find(OwnerClient) == null)
        {
            return;
        }

        ObjectId ownShip = RequiredOwnerPlayer.Ship != null ? RequiredOwnerPlayer.Ship.Id : ObjectId.None;
        bool ownShipLost = OwnerClient == message.OwnerPlayer && ownShip == message.Object;
        if (ownShipLost && (FailOnShipLost() || RequiredOwnerPlayer.GetGroupSize() == 1))
        {
            Fail();
        }
    }

    public void OnNpcCreated(NpcShip npc)
    {
        if (npc.Controller != Id || ContentPlayer.Find(OwnerClient) == null)
        {
            return;
        }

        if (MarkedObjects.Contains(npc.Nickname))
        {
            Player.MarkObject(OwnerClient, npc.GetId(), true);
        }

        MissionShip? record = FindMissionShip(npc.Nickname);
        if (record != null && record.Jumper)
        {
            Jumpers.Add(new MissionOwnedObject(npc));
        }

        AddToWing(npc);

        foreach (uint label in npc.Labels)
        {
            LabelObjects.Add(label, npc.GetId());
        }
    }

    public void OnNewLeader(NpcShip[] leaders)
    {
        if (leaders[1].Controller != Id)
        {
            return;
        }

        foreach (KeyValuePair<ClientId, MissionPlayer> playerEntry in Players)
        {
            MissionPlayer player = playerEntry.Value;
            if (player == null)
            {
                continue;
            }

            foreach (MissionObjective objective in player.Objectives)
            {
                if (!objective.Hidden && objective.GetObjectiveType() == MissionObjectiveType.ReputationInstance)
                {
                    ObjectId target = FindObjectId(((ReputationInstanceObjective)objective).Object);
                    if (target.IsValid && target == leaders[0].Id)
                    {
                        UpdateObjectives();
                        break;
                    }
                }
            }
        }
    }

    public virtual void UpdateObjectiveResend(ControllerMessage message)
    {
        switch (message)
        {
        case BaseExitMessage exit:
            if (exit.Client == OwnerClient && OwnerClient != ClientId.None)
            {
                ContentModule.Current._resendObjectives = false;
            }
            break;

        case HeartbeatMessage heartbeat:
            if (ContentModule.Current._resendObjectives)
            {
                ResendTimer += heartbeat.Seconds;
                if (ResendTimer >= ObjectiveResendTime)
                {
                    foreach (KeyValuePair<ClientId, MissionPlayer> playerEntry in Players)
                    {
                        MissionPlayer? player = FindPlayer(playerEntry.Key);
                        if (player != null)
                        {
                            player.SetResending(true);
                            player.SendObjectives();
                            player.SetResending(false);
                        }
                    }
                }
            }
            break;

        case PlayerLaunchedMessage launched:
            if (launched.Client == OwnerClient && OwnerClient != ClientId.None)
            {
                ContentModule.Current._resendObjectives = true;
            }
            break;
        }
    }

    public virtual void SetClient(ClientId client)
    {
        OwnerClient = client;
        OwnerPlayer = ContentPlayer.Find(client);
    }

    public virtual void EndMission()
    {
        for (MissionPlayer? player = FirstPlayer(); player != null; player = FirstPlayer())
        {
            RemovePlayerId(player.Id);
        }

        MissionTitle.Clear();
        MissionOffer.Clear();

        Npcs.Clear();
        NpcShips.Clear();
        foreach (MissionFormation formation in Formations)
        {
            formation.Delete();
        }
        Formations.Clear();
        foreach (KeyValuePair<uint, DirectiveList> objects in ObjectLists)
        {
            objects.Value.Clear();
        }
        ObjectLists.Clear();
        foreach (KeyValuePair<uint, List<MetaBehaviorDefinition>> behaviors in MetaBehaviors)
        {
            behaviors.Value.Clear();
        }
        MetaBehaviors.Clear();
        foreach (MissionSolar solar in Solars)
        {
            solar.Delete();
        }
        Solars.Clear();
        RandomEncounters.Clear();

        Ended = true;
    }

    public virtual void Succeed()
    {
        ContentPlayer? owner = ContentPlayer.Find(OwnerClient);
        if (owner == null)
        {
            EndMission();
            return;
        }

        owner.RewardGroup((int)((uint)Reward / owner.GetGroupSize()));

        foreach (KeyValuePair<ClientId, MissionPlayer> playerEntry in Players)
        {
            playerEntry.Value.ClearObjectives();
            playerEntry.Value.SendObjectives();
        }

        EndMission();
        owner.EndMission(VisitedMissionState.Succeeded, true);
    }

    public virtual void Fail()
    {
        foreach (KeyValuePair<ClientId, MissionPlayer> playerEntry in Players)
        {
            playerEntry.Value.ClearObjectives();
            playerEntry.Value.SendObjectives();
        }

        ContentPlayer? owner = ContentPlayer.Find(OwnerClient);
        if (owner != null && owner.GetMission() == Id)
        {
            EndMission();
            owner.EndMission(VisitedMissionState.Failed, true);
        }
        else
        {
            EndMission();
        }
    }

    public virtual MissionPlayer? GetPlayer(ClientId id)
    {
        bool found = Players.TryGetValue(id, out MissionPlayer? existing);
        if (found)
        {
            return existing;
        }

        ContentPlayer? record = ContentPlayer.Find(id);
        if (record == null || (!GameApi.SinglePlayer() && record.GetSystem() == null))
        {
            return null;
        }

        MissionPlayer player = new(id, this);
        Players.TryAdd(id, player);
        return player;
    }

    public virtual MissionPlayer? FindPlayer(ClientId id)
    {
        bool found = Players.TryGetValue(id, out MissionPlayer? player);
        return found ? player : null;
    }

    public virtual MissionPlayer? FirstPlayer()
    {
        return Players.Count != 0 ? Players.Values.First() : null;
    }

    public MissionPlayer RequiredFirstPlayer => FirstPlayer() ?? throw new InvalidOperationException("The mission has no player.");

    public virtual void RemovePlayerId(ClientId id)
    {
        RemovePlayer(FindPlayer(id));
    }

    public virtual void RemovePlayer(MissionPlayer? player)
    {
        if (player == null)
        {
            return;
        }

        player.Objectives.DeleteAll();
        player.SendObjectives();
        Players.Remove(player.Id);
        player.Delete();
    }

    public void ShowObjective(in IdString objective, bool show)
    {
        foreach (KeyValuePair<ClientId, MissionPlayer> playerEntry in Players)
        {
            MissionPlayer player = playerEntry.Value;
            if (player == null)
            {
                continue;
            }

            foreach (MissionObjective shown in player.Objectives)
            {
                if (objective.Id == shown.Id.Id)
                {
                    shown.Hidden = !show;
                    break;
                }
            }
        }
    }

    public void SetObjectiveState(in IdString objective, ObjectiveState state)
    {
        foreach (KeyValuePair<ClientId, MissionPlayer> playerEntry in Players)
        {
            MissionPlayer player = playerEntry.Value;
            if (player == null)
            {
                continue;
            }

            foreach (MissionObjective shown in player.Objectives)
            {
                if (objective.Id == shown.Id.Id)
                {
                    shown.Objective.State = state;
                    if (shown.Index > -1)
                    {
                        Player.SetMissionObjectiveState(player.Id, Id, shown.Index, state);
                    }
                }
            }
        }
    }

    public void ClearObjectives()
    {
        foreach (KeyValuePair<ClientId, MissionPlayer> playerEntry in Players)
        {
            playerEntry.Value.Objectives.DeleteAll();
            playerEntry.Value.SendObjectives();
        }
    }

    public void HideObjectives()
    {
        foreach (KeyValuePair<ClientId, MissionPlayer> playerEntry in Players)
        {
            MissionPlayer player = playerEntry.Value;
            if (player == null)
            {
                continue;
            }

            foreach (MissionObjective objective in player.Objectives)
            {
                objective.Hidden = true;
            }
        }
    }

    public void UpdateObjectives()
    {
        foreach (KeyValuePair<ClientId, MissionPlayer> playerEntry in Players)
        {
            UpdatePlayerObjectives(playerEntry.Key);
        }
    }

    public void UpdatePlayerObjectives(ClientId id)
    {
        MissionPlayer player = FindPlayer(id) ?? throw new InvalidOperationException("The player is not in the mission.");
        int index = 0;

        foreach (MissionObjective objective in player.Objectives)
        {
            if (objective.Hidden)
            {
                objective.Index = -1;
                continue;
            }

            if (index != 0)
            {
                objective.Objective.State = new() { Kind = ObjectiveKind.Step };
            }
            objective.Index = index++;
        }
        player.SendObjectives();
    }

    public void MarkObject(ObjectId objectId, bool marked, string name)
    {
        name = NameLimits.Cut(name, NameLimits.Nickname);

        if (ContentPlayer.Find(OwnerClient) == null)
        {
            return;
        }

        Player.MarkObject(RequiredOwnerPlayer.GetClient(), objectId, marked);

        if (!marked)
        {
            MarkedObjects.Remove(name);
        }
        else if (!MarkedObjects.Contains(name))
        {
            MarkedObjects.Add(name);
        }
    }

    public bool HasLabel(ObjectId objectId, uint label)
    {
        NpcShip? ship = FindShip(objectId);
        MissionSolar? solar = FindSolar(objectId);
        MissionLoot? loot = FindLoot(objectId);

        if (ship != null && ship.HasLabel(label))
        {
            return true;
        }
        if (solar != null && solar.HasLabel(label))
        {
            return true;
        }
        return loot != null && loot.HasLabel(label);
    }

    internal const float HeartbeatInterval = (float)(1.0f / 30.0f);
    internal const float ObjectiveResendTime = 180.0f;

    internal static void EraseClient(List<ClientId> clients, ClientId client)
    {
        clients.Remove(client);
    }
    public static readonly uint LocalObjectiveId = NicknameId.Create("LOCAL_OBJECTIVE");
    public static readonly uint RandomEncounterId = NicknameId.Create("Mission_Random_Encounter");

    public virtual void ReadIni(IniFileReader ini)
    {
        ini.Reset();
        MissionTitle.Clear();
        MissionOffer.Clear();

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("MsnLoot"))
            {
                Loots.Add(new MissionLoot());
                MissionLoot loot = Loots[^1];

                while (ini.ReadValue())
                {
                    if (ini.IsValue("nickname"))
                    {
                        loot.Name = ini.GetValueString(0);
                        loot.Labels.Add(NicknameId.Create(loot.Name));
                    }
                    else if (ini.IsValue("archetype"))
                    {
                        string archetype = NameLimits.Cut(ini.GetValueString(0), NameLimits.LongName);
                        GameApi.GetEquipmentId(ref loot.Loot.ArchetypeId, archetype);
                    }
                    else if (ini.IsValue("string_id"))
                    {
                        loot.Loot.Infocard = (StringId)ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("position"))
                    {
                        loot.Loot.Position = ReadVector(ini);
                    }
                    else if (ini.IsValue("rel_pos_obj"))
                    {
                        loot.RelativeObject = ini.GetValueString(0);
                        loot.RelativePosition = true;
                    }
                    else if (ini.IsValue("rel_pos_offset"))
                    {
                        float z = (float)ini.GetValueNumber(2);
                        float y = (float)ini.GetValueNumber(1);
                        float x = (float)ini.GetValueNumber(0);
                        loot.RelativeOffset = new Vector(x, y, z);
                    }
                    else if (ini.IsValue("orientation"))
                    {
                        loot.Loot.Orientation = new Matrix3(ReadQuaternion(ini));
                    }
                    else if (ini.IsValue("velocity"))
                    {
                        loot.Loot.Velocity = ReadVector(ini);
                    }
                    else if (ini.IsValue("angular_velocity"))
                    {
                        loot.Loot.AngularVelocity = ReadVector(ini);
                    }
                    else if (ini.IsValue("equip_amount"))
                    {
                        loot.Loot.Count = (uint)ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("health"))
                    {
                        loot.Loot.HitPointsFraction = ini.GetValueFloat(0);
                    }
                    else if (ini.IsValue("label"))
                    {
                        loot.Labels.Add(NicknameId.Create(ini.GetValueString(0)));
                    }
                    else if (ini.IsValue("can_jettison"))
                    {
                        loot.IsMissionLoot = !ini.GetValueBool(0);
                    }
                }
            }
            else if (ini.IsHeader("MsnSolar"))
            {
                Solars.Add(new MissionSolar());
                MissionSolar solar = Solars[^1];

                while (ini.ReadValue())
                {
                    if (ini.IsValue("nickname"))
                    {
                        solar.Name = ini.GetValueString();
                        solar.Labels.Add(NicknameId.Create(solar.Name));
                    }
                    else if (ini.IsValue("position"))
                    {
                        float z = (float)ini.GetValueNumber(2);
                        float y = (float)ini.GetValueNumber(1);
                        float x = (float)ini.GetValueNumber(0);
                        solar.Transform.Translation = new Vector(x, y, z);
                    }
                    else if (ini.IsValue("orientation"))
                    {
                        solar.Transform.Orientation = new Matrix3(ReadQuaternion(ini));
                    }
                    else if (ini.IsValue("faction"))
                    {
                        Reputations.GetReputationGroup(ref solar.Faction, ini.GetValueString());
                    }
                    else if (ini.IsValue("string_id"))
                    {
                        solar.Text.BeginMadLib((StringId)ini.GetValueInt(0));
                    }
                    else if (ini.IsValue("pilot"))
                    {
                        if (Pilots.LoadPersonality(NicknameId.Create(ini.GetValueString(0)), solar.Personality))
                        {
                            solar.HasPilot = true;
                        }
                    }
                    else if (ini.IsValue("archetype"))
                    {
                        solar.Archetype = ArchetypeId.FromNickname(ini.GetValueString());
                    }
                    else if (ini.IsValue("loadout"))
                    {
                        GameApi.GetLoadoutId(ref solar.Loadout, ini.GetValueString());
                    }
                    else if (ini.IsValue("system"))
                    {
                        GameApi.GetSystemId(ref solar.System, ini.GetValueString(0));
                    }
                    else if (ini.IsValue("base"))
                    {
                        GameApi.GetBaseId(ref solar.Base, ini.GetValueString());
                    }
                    else if (ini.IsValue("voice"))
                    {
                        GameApi.GetVoiceId(ref solar.Voice, ini.GetValueString(0));
                    }
                    else if (ini.IsValue("radius"))
                    {
                        solar.Radius = (float)ini.GetValueNumber(0);
                    }
                    else if (ini.IsValue("label"))
                    {
                        solar.Labels.Add(NicknameId.Create(ini.GetValueString()));
                    }
                    else if (ini.IsValue("costume"))
                    {
                        SpaceNpc.ReadCostume(ref solar.Costume, ini);
                    }
                    else if (ini.IsValue("visit"))
                    {
                        if (string.Equals(ini.GetValueString(0), "unknowable", StringComparison.OrdinalIgnoreCase))
                        {
                            solar.Visit = VisitState.Never;
                        }
                    }
                }
            }
            else if (ini.IsHeader("MsnShip") || ini.IsHeader("MsnFormation"))
            {
                Formations.Add(new MissionFormation());
                ReadShip(ini, Formations[^1], Formations);
            }
            else if (ini.IsHeader("MsnRandEnc"))
            {
                MissionRandomEncounter encounter = new();
                encounter.Enabled = false;

                while (ini.ReadValue())
                {
                    if (ini.IsValue("nickname"))
                    {
                        encounter.Name = ini.GetValueString(0);
                        encounter.Id = ini.GetValueString(0);
                    }
                    else if (ini.IsValue("encounter_type"))
                    {
                        CreateRandomEncounter(encounter, ini.GetValueString(0), ini);
                        if (encounter.Parameters != null)
                        {
                            encounter.Parameters.Labels.Add(encounter.Id.Id);
                            encounter.Parameters.Labels.Add(RandomEncounterId);
                            encounter.Parameters.Controller = Id;
                            encounter.Parameters.Player = OwnerPlayer;
                        }
                    }
                }

                if (encounter.Parameters != null)
                {
                    RandomEncounters.Add(encounter);
                }
            }
            else if (ini.IsHeader("ObjList"))
            {
                DirectiveList objects = new();
                IdString nickname = new();
                NpcDirective.ReadObjectiveList(ini, objects, ref nickname);
                ObjectLists.TryAdd(nickname.GetId(), objects);
            }
            else if (ini.IsHeader("MetaBehavior"))
            {
                List<MetaBehaviorDefinition> behaviors = new();
                IdString nickname = new();
                MetaBehavior.ReadDefinitions(ini, behaviors, ref nickname);
                MetaBehaviors.TryAdd(nickname.GetId(), behaviors);
            }
            else if (ini.IsHeader("Dialog"))
            {
                ini.ReadValue();
                if (ini.IsValue("nickname"))
                {
                    uint nickname = NicknameId.Create(ini.GetValueString(0));
                    Dialog dialog = new(Id);
                    dialog.Read(ini);
                    ContentModule.Current._dialogs.TryAdd(nickname, dialog);
                }
            }
            else if (ini.IsHeader("Mission"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("mission_title"))
                    {
                        MissionTitle.BeginMadLib((StringId)ini.GetValueInt(0));
                    }
                    else if (ini.IsValue("mission_offer"))
                    {
                        MissionOffer.BeginMadLib((StringId)ini.GetValueInt(0));
                    }
                    else if (ini.IsValue("reward"))
                    {
                        Reward = ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("npc_ship_file"))
                    {
                        IniFileReader npcIni = new();
                        ContentData.OpenIni(ini.GetValueString(0), npcIni);
                        NpcShipArchetype.LoadAll(npcIni, NpcShipArchetypes);
                        npcIni.Close();
                    }
                }
            }
            else if (ini.IsHeader("NNObjective"))
            {
                MissionObjective.Read(ini, this, RequiredFirstPlayer.Objectives);
            }
        }
    }

    public void ReadShip(IniFileReader ini, MissionFormation ship, List<MissionFormation> ships)
    {
        ship.Ships.Add(new MissionShip());
        MissionShip member = ship.Ships[^1];
        MissionShip dropped = new();

        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                ship.Nickname = ini.GetValueString();
                member.Nickname = ship.Nickname;
                member.Labels.Add(NicknameId.Create(ini.GetValueString()));
            }
            else if (ini.IsValue("npc"))
            {
                member.NpcNickname = ini.GetValueString();
            }
            else if (ini.IsValue("random_name"))
            {
                member.RandomName = ini.GetBool(0);
            }
            else if (ini.IsValue("label"))
            {
                member.Labels.Add(NicknameId.Create(ini.GetValueString()));
            }
            else if (ini.IsValue("init_objectives"))
            {
                if (member.InitialMetaBehavior.IsEmpty())
                {
                    member.InitialObjectives = ini.GetValueString(0);
                }
            }
            else if (ini.IsValue("init_metabehavior"))
            {
                if (member.InitialObjectives.IsEmpty())
                {
                    member.InitialMetaBehavior = ini.GetValueString(0);
                }
            }
            else if (ini.IsValue("jumper"))
            {
                bool jumper = ini.GetBool(0);
                member.Jumper = jumper;
                member.OriginalJumpFlag = jumper;
            }
            else if (ini.IsValue("cargo"))
            {
                GoodId good = GoodId.None;
                if (GameApi.GetGoodId(ref good, ini.GetValueString(0)))
                {
                    member.Cargo.Add(new GoodCount(good, (uint)DoubleToInt(ini.GetValueNumber(1))));
                }
            }
            else if (ini.IsValue("hit_points"))
            {
                int hitPoints = ini.GetValueInt(0);
                member.HitPoints = hitPoints;
                member.InitialHitPoints = hitPoints;
            }
            else if (ini.IsValue("radius"))
            {
                member.Radius = (float)ini.GetValueNumber(0);
            }
            else if (ini.IsValue("system"))
            {
                SystemId system = SystemId.None;
                if (GameApi.GetSystemId(ref system, ini.GetValueString(0)))
                {
                    SystemInfo? info = SystemInfo.Get(system);
                    if (info != null)
                    {
                        ship.System = info;
                    }
                }
            }
            else if (ini.IsValue("position"))
            {
                float z = (float)ini.GetValueNumber(2);
                float y = (float)ini.GetValueNumber(1);
                float x = (float)ini.GetValueNumber(0);
                ship.Transform.Translation = new Vector(x, y, z);
            }
            else if (ini.IsValue("rel_pos"))
            {
                ship.RelativePosition = true;
                ship.RelativeAngle = (float)ini.GetValueNumber(0) * MathConstants.DegreesToRadians;
                ship.RelativeObject = ini.GetValueString(1);
                if (!ini.IsValueEmpty(2))
                {
                    ship.RelativeDistance = (float)ini.GetValueNumber(2);
                }
            }
            else if (ini.IsValue("orientation"))
            {
                ship.HasOrientation = true;
                ship.Transform.Orientation = new Matrix3(ReadQuaternion(ini));
            }
            else if (ini.IsValue("arrival_obj"))
            {
                foreach (MissionShip arriving in ship.Ships)
                {
                    arriving.Radius = 0.0f;
                }
                ship.ArrivalObject = ini.GetValueString(0);
                if (!ini.IsValueEmpty(1))
                {
                    ship.ArrivalIndex = ini.GetValueInt(1);
                }
            }
            else if (ini.IsValue("formation"))
            {
                if (member != dropped)
                {
                    ship.Ships[^1].Delete();
                    ship.Ships.RemoveAt(ship.Ships.Count - 1);
                    member = dropped;
                }
                ship.Formation = ini.GetValueString(0);
            }
            else if (ini.IsValue("ship"))
            {
                if (member != dropped)
                {
                    ship.Ships[^1].Delete();
                    ship.Ships.RemoveAt(ship.Ships.Count - 1);
                    member = dropped;
                }

                string name = NameLimits.Cut(ini.GetValueString(0), NameLimits.Nickname);
                for (int index = 0; index < ships.Count; ++index)
                {
                    if (name == ships[index].Nickname && ships[index].Ships.Count != 0)
                    {
                        ship.Ships.Add(ships[index].Ships[0].Clone());
                        ships[index].Delete();
                        ships.RemoveAt(index);
                        break;
                    }
                }
            }
        }

        dropped.Delete();
    }

    internal static Quaternion ReadQuaternion(IniFileReader ini)
    {
        float z = (float)ini.GetValueNumber(3);
        float y = (float)ini.GetValueNumber(2);
        float x = (float)ini.GetValueNumber(1);
        float w = (float)ini.GetValueNumber(0);
        Quaternion orientation = new(w, x, y, z);
        orientation.Normalize();
        return orientation;
    }

    internal static Vector ReadVector(IniFileReader ini)
    {
        float z = ini.GetValueFloat(2);
        float y = ini.GetValueFloat(1);
        float x = ini.GetValueFloat(0);
        return new Vector(x, y, z);
    }

    internal static void CreateRandomEncounter(MissionRandomEncounter encounter, string type, IniFileReader ini)
    {
        if (string.Equals(type, "TL_Attack", StringComparison.OrdinalIgnoreCase))
        {
            encounter.Parameters = new TradeLaneAttackParameters();
            encounter.Parameterizer = new TradeLaneAttackParameterizer();
            encounter.Parameterizer.Read(encounter.Parameters, ini);
        }
        else if (string.Equals(type, "SP_Attack", StringComparison.OrdinalIgnoreCase))
        {
            encounter.Parameters = new SpaceAttackParameters();
            encounter.Parameterizer = new SpaceAttackParameterizer();
            encounter.Parameterizer.Read(encounter.Parameters, ini);
        }
    }

    public void Save(TextWriter file)
    {
        foreach (MissionFormation wing in StoredFormations)
        {
            foreach (MissionShip ship in wing.Ships)
            {
                WriteDirectives(file, ship.Behavior.Object, ship.Objectives);

                file.WriteLine();
                file.WriteLine("[MsnShipSave]");
                file.WriteLine(Invariant($"nickname = {ship.Nickname}"));
                file.WriteLine(Invariant($"npc = {ship.NpcNickname.Id}"));
                file.WriteLine(Invariant($"random_name = {(ship.RandomName ? 1 : 0)}"));
                file.WriteLine(Invariant($"ol_priority = {(int)ship.ObjectListPriority}"));
                file.WriteLine(Invariant($"jumper = {(ship.Jumper ? 1 : 0)}"));
                file.WriteLine(Invariant($"original_jump_flag = {(ship.OriginalJumpFlag ? 1 : 0)}"));
                file.WriteLine(Invariant($"hit_pts = {ship.HitPoints}"));
                file.WriteLine(Invariant($"radius = {ship.Radius:F6}"));
                foreach (uint label in ship.Labels)
                {
                    file.WriteLine(Invariant($"label = {label}"));
                }
            }

            file.WriteLine();
            file.WriteLine("[MsnWingSave]");
            file.WriteLine(Invariant($"nickname = {wing.Nickname}"));
            if (!wing.ArrivalObjectId.IsValid)
            {
                file.WriteLine(Invariant($"position = {wing.Transform.Translation.X:F6}, {wing.Transform.Translation.Y:F6}, {wing.Transform.Translation.Z:F6}"));
                WriteOrientation(file, wing.Transform);
            }
            else
            {
                file.WriteLine(Invariant($"arrival_obj = {wing.ArrivalObjectId}"));
            }
            file.WriteLine(Invariant($"formation = {wing.Formation.Id}"));

            foreach (MissionShip ship in wing.Ships)
            {
                file.WriteLine(Invariant($"ship = {ship.Nickname}"));
            }
        }

        foreach (MissionStoredEncounter encounter in StoredEncounters)
        {
            WriteDirectives(file, encounter.Behavior, encounter.Objectives);

            file.WriteLine();
            file.WriteLine("[MsnRandEncSave]");
            file.WriteLine(Invariant($"rand_enc_owner = {encounter.Owner.Id}"));
            file.WriteLine(Invariant($"position = {encounter.Transform.Translation.X:F6}, {encounter.Transform.Translation.Y:F6}, {encounter.Transform.Translation.Z:F6}"));
            WriteOrientation(file, encounter.Transform);
            file.WriteLine(Invariant($"num_ships = {encounter.ShipCount}"));
            file.WriteLine(Invariant($"ol_priority = {(int)encounter.ObjectListPriority}"));

            foreach ((VectorSet<uint> classes, float _) in encounter.ShipTypes)
            {
                file.Write("ship_type = ");
                foreach (uint shipClass in classes)
                {
                    file.Write(Invariant($"{shipClass}, "));
                }
                file.WriteLine("END");
            }

            file.Write("names = ");
            foreach (string name in encounter.Names)
            {
                file.Write(Invariant($"{name}, "));
            }
            file.WriteLine("END");
        }

        if (StoredSolars.Count != 0)
        {
            file.WriteLine();
            file.WriteLine("[MsnSolarSave]");
        }
        foreach (string solar in StoredSolars)
        {
            file.WriteLine(Invariant($"solar_name = {solar}"));
        }

        if (MarkedObjects.Count != 0)
        {
            file.WriteLine();
            file.WriteLine("[MarkObj]");
        }
        foreach (string mark in MarkedObjects)
        {
            file.WriteLine(Invariant($"name = {mark}"));
        }

        if (Invulnerables.Count != 0)
        {
            file.WriteLine();
            file.WriteLine("[Invulnerables]");
        }
        foreach (MissionInvulnerable invulnerable in Invulnerables)
        {
            file.WriteLine(Invariant($"invulnerable = {invulnerable.Name}, {invulnerable.MaxHitPointLoss:F6}, {(invulnerable.AllowPlayerDamage ? 1 : 0)}"));
        }

        if (DecloakedObjects.Count != 0)
        {
            file.WriteLine();
            file.WriteLine("[Decloaked]");
        }
        foreach (string decloaked in DecloakedObjects)
        {
            file.WriteLine(Invariant($"decloaked= {decloaked}"));
        }

        if (Vibes.Count != 0)
        {
            file.WriteLine();
            file.WriteLine("[MsnVibeInfo]");
            foreach (MissionVibe vibe in Vibes)
            {
                string target = vibe.ToNickname.Length != 0 ? vibe.ToNickname : "empty";
                string from = vibe.FromNickname.Length != 0 ? vibe.FromNickname : "empty";
                file.WriteLine(Invariant($"vibe = {from}, {target}, {(uint)vibe.FromReputation}, {(uint)vibe.ToReputation}, {vibe.Attitude:F6}"));
            }
        }

        MissionObjective.WriteAll(file, RequiredFirstPlayer.Objectives);
    }

    public void Load(IniFileReader ini)
    {
        ini.Reset();

        List<MissionShip> ships = new();
        DirectiveList objectives = new();
        List<MetaBehaviorDefinition> behaviors = new();

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("RandomEncounter"))
            {
                ReadRandomEncounter(ini);
            }
            else if (ini.IsHeader("MObjective"))
            {
                IdString nickname = new();
                NpcDirective.ReadObjectiveList(ini, objectives, ref nickname);
            }
            else if (ini.IsHeader("MetaBehavior"))
            {
                IdString nickname = new();
                MetaBehavior.ReadDefinitions(ini, behaviors, ref nickname);
            }
            else if (ini.IsHeader("MsnShipSave"))
            {
                MissionShip ship = new();

                while (ini.ReadValue())
                {
                    if (ini.IsValue("nickname"))
                    {
                        ship.Nickname = ini.GetValueString(0);
                    }
                    else if (ini.IsValue("npc"))
                    {
                        ship.NpcNickname.Id = (uint)ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("random_name"))
                    {
                        ship.RandomName = ini.GetValueBool(0);
                    }
                    else if (ini.IsValue("jumper"))
                    {
                        ship.Jumper = ini.GetValueBool(0);
                    }
                    else if (ini.IsValue("original_jump_flag"))
                    {
                        ship.OriginalJumpFlag = ini.GetValueBool(0);
                    }
                    else if (ini.IsValue("label"))
                    {
                        ship.Labels.Add((uint)ini.GetValueInt(0));
                    }
                    else if (ini.IsValue("ol_priority"))
                    {
                        ship.ObjectListPriority = (ShipAi.DirectivePriority)ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("hit_pts"))
                    {
                        ship.HitPoints = ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("radius"))
                    {
                        ship.Radius = (float)ini.GetValueNumber(0);
                    }
                }

                ship.InitialObjectives.Id = LocalObjectiveId;
                ship.Objectives.CopyFrom(objectives);
                if (behaviors.Count != 0)
                {
                    ship.Objectives.Clear();
                    ship.InitialMetaBehavior.Id = LocalObjectiveId;

                    using CountedReference<MetaBehavior> behavior = new();
                    MetaBehavior.Create(behaviors[0], behavior);
                    ship.Behavior.CopyFrom(behavior.Object);
                }
                ships.Add(ship);
                objectives.Clear();
            }
            else if (ini.IsHeader("MsnRandEncSave"))
            {
                MissionStoredEncounter encounter = new();

                while (ini.ReadValue())
                {
                    if (ini.IsValue("rand_enc_owner"))
                    {
                        encounter.Owner.Id = (uint)ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("position"))
                    {
                        float z = (float)ini.GetValueNumber(2);
                        float y = (float)ini.GetValueNumber(1);
                        float x = (float)ini.GetValueNumber(0);
                        encounter.Transform.Translation = new Vector(x, y, z);
                    }
                    else if (ini.IsValue("ol_priority"))
                    {
                        encounter.ObjectListPriority = (ShipAi.DirectivePriority)ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("orientation"))
                    {
                        encounter.Transform.Orientation = ReadOrientation(ini);
                    }
                    else if (ini.IsValue("num_ships"))
                    {
                        encounter.ShipCount = ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("ship_type"))
                    {
                        VectorSet<uint> classes = new();
                        for (int valueIndex = 0; valueIndex < 32 && string.CompareOrdinal(ini.GetValueString((uint)valueIndex), "END") != 0; valueIndex++)
                        {
                            classes.AddUnique((uint)ini.GetValueInt((uint)valueIndex));
                        }
                        encounter.ShipTypes.Add((classes, 1.0f));
                    }
                    else if (ini.IsValue("names"))
                    {
                        for (int valueIndex = 0; valueIndex < 32 && string.CompareOrdinal(ini.GetValueString((uint)valueIndex), "END") != 0; valueIndex++)
                        {
                            encounter.Names.Add(NameLimits.Cut(ini.GetValueString((uint)valueIndex), NameLimits.Nickname));
                        }
                    }
                }

                encounter.Objectives.CopyFrom(objectives);
                StoredEncounters.Add(encounter);
                objectives.Clear();
            }
            else if (ini.IsHeader("MsnWingSave"))
            {
                MissionFormation wing = new();

                while (ini.ReadValue())
                {
                    if (ini.IsValue("nickname"))
                    {
                        wing.Nickname = ini.GetValueString(0);
                    }
                    else if (ini.IsValue("position"))
                    {
                        float z = (float)ini.GetValueNumber(2);
                        float y = (float)ini.GetValueNumber(1);
                        float x = (float)ini.GetValueNumber(0);
                        wing.Transform.Translation = new Vector(x, y, z);
                    }
                    else if (ini.IsValue("orientation"))
                    {
                        wing.Transform.Orientation = ReadOrientation(ini);
                    }
                    else if (ini.IsValue("arrival_obj"))
                    {
                        wing.ArrivalObjectId = new ObjectId((uint)ini.GetValueInt(0));
                    }
                    else if (ini.IsValue("formation"))
                    {
                        wing.Formation.Id = (uint)ini.GetValueInt(0);
                    }
                }

                wing.Ships.Clear();
                foreach (MissionShip ship in ships)
                {
                    wing.Ships.Add(ship.Clone());
                }
                foreach (MissionShip ship in ships)
                {
                    ship.Delete();
                }
                ships.Clear();
                StoredFormations.Add(wing);
            }
            else if (ini.IsHeader("MsnSolarSave"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("solar_name"))
                    {
                        StoredSolars.Add(NameLimits.Cut(ini.GetValueString(0), NameLimits.Nickname));
                    }
                }
            }
            else if (ini.IsHeader("MarkObj"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("name"))
                    {
                        MarkedObjects.Add(NameLimits.Cut(ini.GetValueString(0), NameLimits.Nickname));
                    }
                }
            }
            else if (ini.IsHeader("Invulnerables"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("invulnerable"))
                    {
                        bool allowPlayerDamage = ini.GetValueBool(2);
                        float value = (float)ini.GetValueNumber(1);
                        Invulnerables.Add(new MissionInvulnerable(NameLimits.Cut(ini.GetIndexedValue(0), NameLimits.Nickname), value, allowPlayerDamage));
                    }
                }
            }
            else if (ini.IsHeader("Decloaked"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("decloaked"))
                    {
                        DecloakedObjects.Add(NameLimits.Cut(ini.GetValueString(0), NameLimits.Nickname));
                    }
                }
            }
            else if (ini.IsHeader("MsnVibeInfo"))
            {
                ReadVibeInfo(ini);
            }
        }

        behaviors.Clear();
        objectives.Clear();
        foreach (MissionShip ship in ships)
        {
            ship.Delete();
        }
    }

    public void ReadRandomEncounter(IniFileReader ini)
    {
        string nickname = "";

        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname = ini.GetValueString(0);
            }
            else if (ini.IsValue("enabled"))
            {
                if (string.Equals(nickname, "RandomMission", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (MissionRandomEncounter encounter in RandomEncounters)
                {
                    if (string.Equals(encounter.Name, nickname, StringComparison.OrdinalIgnoreCase))
                    {
                        encounter.Enabled = ini.GetValueBool(0);
                        if (encounter.Enabled)
                        {
                            encounter.ShipsJoined = 0;
                        }
                        else if (!ini.IsValueEmpty(1))
                        {
                            encounter.ShipsJoined = ini.GetValueInt(1);
                        }
                    }
                }
            }
            else if (ini.IsValue("encounter_type") && string.Equals(nickname, "RandomMission", StringComparison.OrdinalIgnoreCase))
            {
                string type = ini.GetValueString(0);
                MissionRandomEncounter encounter = new();
                encounter.Name = nickname;
                encounter.Enabled = false;

                if (string.CompareOrdinal(type, "TL_Attack") == 0)
                {
                    encounter.Parameters = new TradeLaneAttackParameters();
                    encounter.Parameterizer = new TradeLaneAttackParameterizer();
                    encounter.Parameterizer.Read(encounter.Parameters, ini);
                }
                else if (string.CompareOrdinal(type, "SP_Attack") == 0)
                {
                    encounter.Parameters = new SpaceAttackParameters();
                    encounter.Parameterizer = new SpaceAttackParameterizer();
                    encounter.Parameterizer.Read(encounter.Parameters, ini);
                }

                if (encounter.Parameters != null)
                {
                    encounter.Parameters.Controller = Id;
                    encounter.Parameters.Player = OwnerPlayer;
                    RandomEncounters.Add(encounter);
                }
            }
        }
    }

    public void SaveRandomEncounters(TextWriter file)
    {
        foreach (MissionRandomEncounter encounter in RandomEncounters)
        {
            file.WriteLine("[RandomEncounter]");
            file.WriteLine(Invariant($"nickname = {encounter.Name}"));
            file.WriteLine(Invariant($"enabled = {(encounter.Enabled ? 1 : 0)}, {encounter.ShipsJoined}"));
            encounter.Parameters?.Dump(file);
            file.WriteLine();
        }
    }

    public void StoreObjects()
    {
        foreach (MissionFormation stored in StoredFormations)
        {
            stored.Delete();
        }
        StoredFormations.Clear();
        foreach (MissionStoredEncounter stored in StoredEncounters)
        {
            stored.Delete();
        }
        StoredEncounters.Clear();
        StoredSolars.Clear();

        Dictionary<int, List<NpcShip>> followers = new();
        List<int> leaders = new();

        SystemInfo? system = null;
        if (ContentPlayer.Find(OwnerClient) != null)
        {
            system = RequiredOwnerPlayer.GetSystem();
        }

        foreach (KeyValuePair<ObjectId, NpcShip> shipEntry in NpcShips)
        {
            NpcShip npc = shipEntry.Value;

            if (npc.HasLabel(RandomEncounterId))
            {
                foreach (MissionRandomEncounter wing in RandomEncounters)
                {
                    if (!npc.HasLabel(wing.Id.Id))
                    {
                        continue;
                    }

                    MissionStoredEncounter? record = StoredEncounters.Find(stored => stored.Leader == npc.GetLeaderId());
                    bool found = record != null;
                    if (record == null)
                    {
                        record = new MissionStoredEncounter();
                        StoredEncounters.Add(record);
                        record.Owner = wing.Id;
                        record.Leader = npc.GetLeaderId();
                        record.ObjectListPriority = npc.GetPriority();
                        record.ShipCount = 1;
                    }
                    else
                    {
                        record.ShipCount++;
                    }

                    record.ShipTypes.Add((new VectorSet<uint>(npc.Members), 1.0f));
                    record.Names.Add(NameLimits.Cut(npc.Nickname, NameLimits.Nickname));

                    if (npc.FormationPosition == 0 || npc.Leader == -1)
                    {
                        record.Transform.Translation = npc.GetPosition();
                        record.Transform.Orientation = npc.GetOrientation();
                        if (found)
                        {
                            record.ObjectListPriority = npc.GetPriority();
                        }

                        if (npc.Behavior.Object != null)
                        {
                            record.Behavior = npc.Behavior.Object;
                            record.Behavior.SetOwner(null);
                        }
                        else
                        {
                            record.Objectives.CopyFrom(npc.GetDirectives());
                        }
                    }
                    break;
                }
            }
            else if (npc.DespawnTime == NpcDespawnTime.Never)
            {
                int leader = npc.Leader;
                if (leader != -1)
                {
                    if (!followers.TryGetValue(leader, out List<NpcShip>? group))
                    {
                        group = new List<NpcShip>();
                        followers.Add(leader, group);
                        leaders.Add(leader);
                    }
                    group.Add(npc);
                    continue;
                }

                MissionFormation? source = FindMissionFormation(npc.Nickname);
                if (source == null)
                {
                    continue;
                }

                StoredFormations.Add(source.Clone());
                MissionFormation formation = StoredFormations[^1];

                Formation? shape = npc.Formation;
                if (shape != null)
                {
                    formation.Formation = shape.Id;
                }

                MissionShip record = FindMissionShip(npc.Nickname) ?? throw new InvalidOperationException($"The mission has no record of the ship {npc.Nickname}.");
                record.ObjectListPriority = npc.GetPriority();
                record.HitPoints = GetHitPoints(npc);

                SystemInfo? shipSystem = npc.GetSystem();
                if (shipSystem != null)
                {
                    if (system != null && shipSystem.GetId() == system.GetId())
                    {
                        formation.Transform.Translation = npc.GetPosition();
                        formation.Transform.Orientation = npc.GetOrientation();
                    }
                }
                else if (record.Jumper)
                {
                    formation.ArrivalObjectId = JumpGate;
                }

                foreach (MissionShip copied in formation.Ships)
                {
                    copied.Delete();
                }
                formation.Ships.Clear();
                record.HitPoints = GetHitPoints(npc);
                formation.Ships.Add(record.Clone());
                StoreShip(formation.Ships[0], npc);
            }
        }

        foreach (int leader in leaders)
        {
            StoredFormations.Add(new MissionFormation());
            MissionFormation formation = StoredFormations[^1];

            MissionFormation? source = null;
            List<MissionShip> ships = new();

            foreach (NpcShip npc in followers[leader])
            {
                if (npc.HasLabel(RandomEncounterId))
                {
                    break;
                }

                MissionShip? record = FindMissionShip(npc.Nickname);
                if (record == null)
                {
                    continue;
                }

                record.ObjectListPriority = npc.GetPriority();
                record.HitPoints = GetHitPoints(npc);

                if (npc.FormationPosition != 0 && npc.Leader != -1)
                {
                    ships.Add(record.Clone());
                    continue;
                }

                source = FindMissionFormation(npc.Nickname);
                if (source == null)
                {
                    break;
                }
                formation.CopyFrom(source);

                Formation? shape = npc.Formation;
                if (shape != null)
                {
                    formation.Formation = shape.Id;
                }

                SystemInfo? shipSystem = npc.GetSystem();
                if (shipSystem != null)
                {
                    if (system != null && shipSystem.GetId() == system.GetId())
                    {
                        formation.Transform.Translation = npc.GetPosition();
                        formation.Transform.Orientation = npc.GetOrientation();
                    }
                }
                else if (record.Jumper)
                {
                    formation.ArrivalObjectId = JumpGate;
                }

                ships.Insert(0, record.Clone());
                StoreShip(ships[0], npc);
            }

            if (source != null)
            {
                foreach (MissionShip replaced in formation.Ships)
                {
                    replaced.Delete();
                }
                formation.Ships.Clear();
                foreach (MissionShip ship in ships)
                {
                    formation.Ships.Add(ship.Clone());
                }
            }

            formation.Ships.SortAsVisualCpp(new FormationPositionLess { Mission = this }.Invoke);

            foreach (MissionShip ship in ships)
            {
                ship.Delete();
            }
        }

        foreach (MissionSolar solar in Solars)
        {
            if (system != null && system.GetId() == solar.System && solar.State == MissionSolarState.InSpace)
            {
                StoredSolars.Add(solar.Name);
            }
        }

        MakeVibes();
    }

    public void RestoreObjects(bool keepHitPoints)
    {
        foreach (MissionFormation wing in StoredFormations)
        {
            if (!keepHitPoints)
            {
                foreach (MissionShip ship in wing.Ships)
                {
                    ship.HitPoints = -1;
                }
            }
            SpawnFormation(wing);
        }

        foreach (MissionStoredEncounter encounter in StoredEncounters)
        {
            foreach (MissionRandomEncounter wing in RandomEncounters)
            {
                if (encounter.Owner.Id == wing.Id.Id && wing.Parameters is { } parameters)
                {
                    parameters.CreateShips(encounter.Transform, encounter.ShipCount,
                        encounter.Objectives.Clone(), encounter.ShipTypes, encounter.Names,
                        encounter.ObjectListPriority, ObjectId.None);
                    break;
                }
            }
        }

        foreach (MissionFormation wing in StoredFormations)
        {
            if (wing.Ships.Count == 0)
            {
                continue;
            }

            MissionShip leader = wing.Ships[0];
            NpcShip? ship = FindShip(leader.Nickname);
            if (ship == null)
            {
                continue;
            }

            if (leader.Behavior.Object != null)
            {
                ship.SetBehavior(leader.Behavior.Object, true, true);
            }
            else
            {
                ship.SetDirectives(leader.Objectives, ship.GetPriority());
            }
        }

        foreach (MissionFormation stored in StoredFormations)
        {
            stored.Delete();
        }
        StoredFormations.Clear();
        foreach (MissionStoredEncounter stored in StoredEncounters)
        {
            stored.Delete();
        }
        StoredEncounters.Clear();
    }

    internal static void WriteOrientation(TextWriter file, in Transform transform)
    {
        Matrix3 orientation = transform.Orientation;
        file.WriteLine(Invariant($"orientation = {orientation.M00:F6},{orientation.M01:F6},{orientation.M02:F6}, {orientation.M10:F6},{orientation.M11:F6},{orientation.M12:F6}, {orientation.M20:F6},{orientation.M21:F6},{orientation.M22:F6}"));
    }

    internal static Matrix3 ReadOrientation(IniFileReader ini)
    {
        Matrix3 orientation = default;
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                orientation[row, column] = (float)ini.GetValueNumber((uint)(row * 3 + column));
            }
        }
        return orientation;
    }

    internal static void WriteDirectives(TextWriter file, MetaBehavior? behavior, DirectiveList objectives)
    {
        if (behavior != null)
        {
            file.WriteLine();
            file.WriteLine("[MetaBehavior]");
            file.Write(((GuideBehavior)behavior).Line);
        }
        else if (objectives.Count != 0)
        {
            file.WriteLine();
            file.WriteLine("[MObjective]");
            foreach (NpcDirective directive in objectives)
            {
                directive.Dump(file);
            }
        }
    }

    internal static void StoreShip(MissionShip record, NpcShip npc)
    {
        if (npc.Behavior.Object != null)
        {
            record.Behavior.CopyFrom(npc.Behavior.Object);
            npc.Behavior.Object.SetOwner(null);
        }
        else
        {
            record.InitialObjectives.Id = LocalObjectiveId;
            record.Objectives.CopyFrom(npc.GetDirectives());
        }
    }

    internal static int GetHitPoints(NpcShip npc)
    {
        float health = 0.0f;
        float maxHealth = 0.0f;
        SpaceObjects.GetHealth(npc.GetId(), ref health, ref maxHealth);
        return FloatToInt(health);
    }

    public void MakeVibes()
    {
        Vibes.Clear();

        if (ContentPlayer.Find(OwnerClient) == null)
        {
            return;
        }

        SystemInfo? system = RequiredOwnerPlayer.GetSystem();
        if (system == null)
        {
            return;
        }

        foreach (KeyValuePair<ObjectId, NpcShip> shipEntry in NpcShips)
        {
            if (!HasVibes(shipEntry.Value))
            {
                continue;
            }

            if (ContentPlayer.Find(OwnerClient) != null)
            {
                Vibes.Add(new MissionVibe(shipEntry.Value.GetNickname(), PlayerShip.ScriptNickname,
                    GetPlayerAttitude(shipEntry.Key, OwnerClient)));
            }

            foreach (KeyValuePair<ObjectId, NpcShip> other in NpcShips)
            {
                if (!HasVibes(other.Value))
                {
                    continue;
                }

                float attitude = 0.0f;
                if (ShipAttitudes.GetShipAttitude(shipEntry.Key, other.Key, ref attitude))
                {
                    Vibes.Add(new MissionVibe(shipEntry.Value.GetNickname(), other.Value.GetNickname(), attitude));
                }
            }

            foreach (MissionSolar solar in Solars)
            {
                if (system.GetId() == solar.System && solar.State == MissionSolarState.InSpace)
                {
                    float attitude = 0.0f;
                    if (ShipAttitudes.GetShipAttitude(shipEntry.Key, solar.Id, ref attitude))
                    {
                        Vibes.Add(new MissionVibe(shipEntry.Value.GetNickname(), solar.Name, attitude));
                    }
                }
            }

            AddGroupVibes(Vibes, VibeGroups, shipEntry.Key, shipEntry.Value.Nickname);
        }

        foreach (MissionSolar solar in Solars)
        {
            if (system.GetId() != solar.System || solar.State != MissionSolarState.InSpace)
            {
                continue;
            }

            if (ContentPlayer.Find(OwnerClient) != null)
            {
                Vibes.Add(new MissionVibe(solar.Name, PlayerShip.ScriptNickname, GetPlayerAttitude(solar.Id, OwnerClient)));
            }

            foreach (KeyValuePair<ObjectId, NpcShip> shipEntry in NpcShips)
            {
                if (!HasVibes(shipEntry.Value))
                {
                    continue;
                }

                float attitude = 0.0f;
                if (ShipAttitudes.GetShipAttitude(solar.Id, shipEntry.Key, ref attitude))
                {
                    Vibes.Add(new MissionVibe(solar.Name, shipEntry.Value.GetNickname(), attitude));
                }
            }

            foreach (MissionSolar other in Solars)
            {
                if (system.GetId() == other.System && other.State == MissionSolarState.InSpace)
                {
                    float attitude = 0.0f;
                    if (ShipAttitudes.GetShipAttitude(solar.Id, other.Id, ref attitude))
                    {
                        Vibes.Add(new MissionVibe(solar.Name, other.Name, attitude));
                    }
                }
            }

            AddGroupVibes(Vibes, VibeGroups, solar.Id, solar.Name);
        }

        int playerReputation = -1;
        Player.GetReputation(OwnerClient, ref playerReputation);
        foreach (int group in VibeGroups)
        {
            MissionVibe vibe = new();
            vibe.FromReputation = group;
            vibe.ToNickname = PlayerShip.ScriptNickname;
            Reputations.GetAttitude(group, playerReputation, ref vibe.Attitude);
            Vibes.Add(vibe);
        }
    }

    public void ApplyVibes()
    {
        foreach (MissionVibe vibe in Vibes)
        {
            int from = -1;
            int target = -1;

            if (vibe.FromNickname.Length != 0)
            {
                SpaceObjects.GetReputation(FindObjectId(vibe.FromNickname), ref from);
            }
            else
            {
                from = vibe.FromReputation;
            }

            if (vibe.ToNickname.Length != 0)
            {
                SpaceObjects.GetReputation(FindObjectId(vibe.ToNickname), ref target);
            }
            else
            {
                target = vibe.ToReputation;
            }

            Reputations.SetAttitude(from, target, vibe.Attitude);
        }
    }

    public void ReadVibeInfo(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (!ini.IsValue("vibe"))
            {
                continue;
            }

            MissionVibe vibe = new();

            if (!string.Equals(ini.GetValueString(0), "empty", StringComparison.OrdinalIgnoreCase))
            {
                vibe.FromNickname = ini.GetValueString(0);
            }
            else
            {
                VibeGroups.AddUnique(ini.GetValueInt(2));
            }

            if (!string.Equals(ini.GetValueString(1), "empty", StringComparison.OrdinalIgnoreCase))
            {
                vibe.ToNickname = ini.GetValueString(1);
            }
            else
            {
                VibeGroups.AddUnique(ini.GetValueInt(3));
            }

            vibe.FromReputation = ini.GetValueInt(2);
            vibe.ToReputation = ini.GetValueInt(3);
            vibe.Attitude = ini.GetValueFloat(4);
            Vibes.Add(vibe);
        }
    }

    internal static bool HasVibes(NpcShip npc)
    {
        return npc.DespawnTime == NpcDespawnTime.Never || npc.HasLabel(RandomEncounterId);
    }

    internal static float GetPlayerAttitude(ObjectId objectId, ClientId client)
    {
        float attitude = 0.0f;
        int reputation = 0;
        int playerReputation = 0;
        SpaceObjects.GetReputation(objectId, ref reputation);
        Player.GetReputation(client, ref playerReputation);
        Reputations.GetAttitude(reputation, playerReputation, ref attitude);
        return attitude;
    }

    internal static void AddGroupVibes(List<MissionVibe> vibes, VectorSet<int> groups, ObjectId objectId, string name)
    {
        int reputation = -1;
        SpaceObjects.GetReputation(objectId, ref reputation);
        foreach (int group in groups)
        {
            MissionVibe fromGroup = new();
            fromGroup.FromReputation = group;
            fromGroup.ToNickname = name;
            Reputations.GetAttitude(group, reputation, ref fromGroup.Attitude);
            vibes.Add(fromGroup);

            MissionVibe towardsGroup = new();
            towardsGroup.FromNickname = name;
            towardsGroup.ToReputation = group;
            Reputations.GetAttitude(reputation, group, ref towardsGroup.Attitude);
            vibes.Add(towardsGroup);
        }
    }

    public void AddShip(NpcShip ship)
    {
        NpcShips.TryAdd(ship.Id, ship);
        ApplyInvulnerable(Invulnerables, ship.Nickname, ship.Id);
        ApplyDecloaked(DecloakedObjects, ship.Nickname, ship.GetId());
    }

    public void UpdateWings(ControllerMessage message)
    {
        if (ContentPlayer.Find(OwnerClient) == null || RequiredOwnerPlayer.Ship == null)
        {
            return;
        }

        foreach (MissionRandomEncounter encounter in RandomEncounters)
        {
            if (encounter is { Enabled: true, Parameterizer: { } parameterizer, Parameters: { } parameters } && parameterizer.HandleEvent(parameters, message))
            {
                encounter.ShipsJoined = 0;
                parameters.Spawn(true);
                encounter.Enabled = false;
            }
        }
    }

    public MissionOwnedObject? FindOwnedShip(string nickname)
    {
        foreach (MissionOwnedObject owned in Jumpers)
        {
            if (nickname == owned.RequiredObject.Nickname)
            {
                return owned;
            }
        }
        return null;
    }

    public void RemoveOwnedShip(ObjectId ship)
    {
        for (int index = 0; index < Jumpers.Count; ++index)
        {
            if (Jumpers[index].RequiredObject.Id == ship)
            {
                Jumpers.RemoveAt(index);
                return;
            }
        }
    }

    public void OnJumpGate(ObjectId ship)
    {
        if (ContentPlayer.Find(OwnerClient) == null || RequiredOwnerPlayer.Ship == null)
        {
            return;
        }

        if (ship == RequiredOwnerPlayer.Ship.Id)
        {
            if (SpaceObjects.GetJumpTarget(RequiredOwnerPlayer.Ship.LastJumpObject, ref JumpSystem, ref JumpGate))
            {
                foreach (MissionOwnedObject owned in Jumpers)
                {
                    if (owned.FollowStage == MissionFollowStage.NotJumping)
                    {
                        owned.FollowStage = MissionFollowStage.JumpsInAfterPlayer;
                        ((NpcShip)owned.RequiredObject).Relocate(null, null, null);
                    }
                }
            }
            return;
        }

        NpcShip? npc = FindShip(ship);
        if (npc != null)
        {
            MissionOwnedObject? owned = FindOwnedShip(npc.Nickname);
            if (owned != null)
            {
                owned.FollowStage = MissionFollowStage.JoinsPlayerAfterJump;
                ((NpcShip)owned.RequiredObject).Relocate(null, null, null);
            }
        }
    }

    public void UpdateJumpers(float delta)
    {
        if (!JumpersWaiting || JumpInTimer == JumpInNotCounting)
        {
            return;
        }

        if (JumpInTimer < JumpInDelay)
        {
            JumpInTimer += delta;
            return;
        }

        foreach (MissionOwnedObject owned in Jumpers)
        {
            if (owned.FollowStage != MissionFollowStage.JumpsInAfterPlayer)
            {
                continue;
            }

            NpcShip npc = (NpcShip)owned.RequiredObject;
            SystemInfo system = SystemInfo.Require(JumpSystem);
            system.JumpIn(npc, JumpGate);
            npc.CancelDirectives();
            npc.SetBehavior(null, false, false);

            ShipSystemEnterMessage @event = new();
            @event.Ship = npc.Id;
            @event.System = system.GetId();
            @event.Gate = ObjectId.None;
            OnShipSystemEnter(@event);
            owned.FollowStage = MissionFollowStage.NotJumping;
        }
        JumpersWaiting = false;
        JumpInTimer = JumpInNotCounting;
    }

    public void OnPlayerJumped(SystemEnterMessage message)
    {
        foreach (MissionOwnedObject owned in Jumpers)
        {
            if (owned.FollowStage == MissionFollowStage.JumpsInAfterPlayer)
            {
                JumpersWaiting = true;
                continue;
            }
            if (owned.FollowStage != MissionFollowStage.JoinsPlayerAfterJump)
            {
                continue;
            }

            ObjectType type = ObjectType.None;
            SpaceObjects.GetType(message.Gate, ref type);

            Transform transform = Transform.Identity;
            SpaceObjects.PositionSelectionType selection = NearPlacePosition;
            Vector position = default;
            Matrix3 orientation = default;

            if (type == ObjectType.JumpGate)
            {
                SpaceObjects.GetLocation(message.Gate, ref position, ref orientation);
                position += new Vector(0.0f, 0.0f, JumpGateExitHeight);
                selection = NearJumpPosition;
                transform.Translation = position;
                transform.Orientation = orientation;
            }
            else if (type == ObjectType.JumpHole)
            {
                SpaceObjects.GetLocation(message.Gate, ref position, ref orientation);
                selection = NearJumpPosition;
                transform.Translation = position;
                transform.Orientation = orientation;
            }
            else if (ContentPlayer.Find(OwnerClient) != null)
            {
                SpaceObjects.GetLocation(RequiredOwnerPlayer.GetShipId(), ref position, ref orientation);
                selection = NearPlacePosition;
                transform.Translation = position;
                transform.Orientation = orientation;
            }

            float radius = 0.0f;
            SpaceObjects.GetRadius(message.Gate, ref radius, ref position);
            float shipRadius = 0.0f;
            Vector center = default;
            SpaceObjects.GetRadius(owned.RequiredObject.GetId(), ref shipRadius, ref center);
            float distance = radius * 1.25f;

            if (SpaceObjects.GetEmptyPosition(message.System, transform, distance, shipRadius, selection, ref position))
            {
                NpcShip npc = (NpcShip)owned.RequiredObject;
                npc.Relocate(SystemInfo.Get(message.System), position, orientation);
                npc.CancelDirectives();

                ShipSystemEnterMessage @event = new();
                @event.Ship = npc.Id;
                @event.System = message.System;
                @event.Gate = message.Gate;
                OnShipSystemEnter(@event);
                owned.FollowStage = MissionFollowStage.NotJumping;
            }
        }
    }

    public void AddToWing(NpcShip ship)
    {
        foreach (MissionRandomEncounter wing in RandomEncounters)
        {
            if (!ship.HasLabel(wing.Id.Id) || wing.Parameters is not { } parameters)
            {
                continue;
            }

            ship.SetDespawnTime(NpcDespawnTime.InWing);

            int leader = ship.Leader;
            bool found = false;
            foreach (MissionWingGroup group in wing.Groups)
            {
                if (leader == group.Leader)
                {
                    ship.Labels.Add(group.MemberLabel.Id);
                    group.Ships.Add(ship.GetId());
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                string name = $"{wing.Name}_frm{wing.NextGroup}";

                MissionWingGroup group = new();
                group.Label = new IdString(name);
                group.MemberLabel = new IdString(name);
                group.Leader = leader;
                group.Ships.Add(ship.GetId());
                ship.Labels.Add(group.MemberLabel.Id);
                wing.Groups.Add(group);
                wing.NextGroup++;
            }

            ++wing.ShipsJoined;
            if (parameters.ShipsCreated == wing.ShipsJoined)
            {
                if (parameters.LaunchObject.IsValid)
                {
                    List<ObjectId> members = new();
                    foreach (MissionWingGroup group in wing.Groups)
                    {
                        for (LinkedListNode<ObjectId>? member = LabelObjects.First(group.MemberLabel.Id); member != null; member = member.Next)
                        {
                            members.Add(member.Value);
                        }
                    }

                    int groupIndex = parameters.Groups.Pick();
                    if (members.Count > 0 && groupIndex != -1)
                    {
                        NpcGroups.FormShips(members.ConvertAll<NpcDirectives>(RequireShip), parameters.Groups[groupIndex].Value.Formation ?? throw new InvalidOperationException("The ship group has no formation."), false);
                    }
                    else
                    {
                        NpcGroups.BreakFormation(ship);
                    }
                }

                Controllers.SendMessage(Id, new EncounterLaunchedMessage { Wings = [wing.Id.Id] });
                wing.ShipsJoined = 0;
            }
            return;
        }
    }

    public void RemoveFromGroups(ObjectId ship)
    {
        foreach (MissionRandomEncounter wing in RandomEncounters)
        {
            for (int index = 0; index < wing.Groups.Count; index++)
            {
                MissionWingGroup group = wing.Groups[index];
                if (group.Ships.Remove(ship))
                {
                    if (group.Ships.Count == 0)
                    {
                        wing.Groups.RemoveAt(index);
                    }
                    break;
                }
            }

            if (wing.Groups.Count == 0)
            {
                wing.Groups.Clear();
                wing.NextGroup = 0;
            }
        }
    }

    public NpcShip? FindGroupShip(string label)
    {
        foreach (MissionRandomEncounter wing in RandomEncounters)
        {
            foreach (MissionWingGroup group in wing.Groups)
            {
                if (!string.Equals(group.Label.GetString(), label, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                foreach (ObjectId id in group.Ships)
                {
                    foreach (KeyValuePair<ObjectId, NpcShip> shipEntry in NpcShips)
                    {
                        if (shipEntry.Value.Id == id)
                        {
                            NpcShip npc = shipEntry.Value;
                            if (npc != null && IsLeader(npc))
                            {
                                return npc;
                            }
                            break;
                        }
                    }
                }
            }
        }
        return null;
    }

    public NpcShip RequireShip(ObjectId ship)
    {
        return FindShip(ship) ?? throw new InvalidOperationException("The mission has no NPC ship of this id.");
    }

    public NpcShip RequireShip(string nickname)
    {
        return FindShip(nickname) ?? throw new InvalidOperationException($"The mission has no NPC ship {nickname}.");
    }

    public MissionShip? FindMissionShip(string nickname)
    {
        foreach (MissionFormation formation in Formations)
        {
            foreach (MissionShip ship in formation.Ships)
            {
                if (string.Equals(ship.Nickname, nickname, StringComparison.OrdinalIgnoreCase))
                {
                    return ship;
                }
            }
        }
        return null;
    }

    public MissionSolar? FindSolar(string nickname)
    {
        foreach (MissionSolar solar in Solars)
        {
            if (string.Equals(solar.Name, nickname, StringComparison.OrdinalIgnoreCase))
            {
                return solar;
            }
        }
        return null;
    }

    public Costume? FindCostume(string nickname)
    {
        MissionShip? ship = FindMissionShip(nickname);
        if (ship != null)
        {
            return Npcs.TryGetValue(ship.NpcNickname.Id, out SpaceNpc? npc) ? npc.Costume : null;
        }

        return FindSolar(nickname)?.Costume;
    }

    public NpcShip? FindShip(ObjectId ship)
    {
        bool found = NpcShips.TryGetValue(ship, out NpcShip? npcShip);
        return found ? npcShip : null;
    }

    public NpcShip? FindShip(string nickname)
    {
        if (ContentPlayer.Find(OwnerClient) != null && RequiredOwnerPlayer.Ship != null)
        {
            foreach (KeyValuePair<ObjectId, NpcShip> shipEntry in NpcShips)
            {
                if (string.Equals(shipEntry.Value.Nickname, nickname, StringComparison.OrdinalIgnoreCase))
                {
                    if (shipEntry.Value != null)
                    {
                        return shipEntry.Value;
                    }
                    break;
                }
            }
        }
        return FindFormationShip(nickname);
    }

    public MissionFormation? FindMissionFormation(string nickname)
    {
        foreach (MissionFormation formation in Formations)
        {
            if (string.Equals(formation.Nickname, nickname, StringComparison.OrdinalIgnoreCase))
            {
                return formation;
            }

            foreach (MissionShip ship in formation.Ships)
            {
                if (string.Equals(ship.Nickname, nickname, StringComparison.OrdinalIgnoreCase))
                {
                    return formation;
                }
            }
        }
        return null;
    }

    public NpcShip? FindFormationShip(string nickname)
    {
        foreach (MissionFormation formation in Formations)
        {
            if (!string.Equals(formation.Nickname, nickname, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (MissionShip ship in formation.Ships)
            {
                foreach (KeyValuePair<ObjectId, NpcShip> shipEntry in NpcShips)
                {
                    if (string.Equals(shipEntry.Value.Nickname, ship.Nickname, StringComparison.OrdinalIgnoreCase))
                    {
                        if (shipEntry.Value != null && IsLeader(shipEntry.Value))
                        {
                            return shipEntry.Value;
                        }
                        break;
                    }
                }
            }
        }
        return FindGroupShip(nickname);
    }

    public ObjectId FindShipId(string nickname)
    {
        if (ContentPlayer.Find(OwnerClient) == null || RequiredOwnerPlayer.Ship == null)
        {
            return ObjectId.None;
        }

        if (string.Equals(nickname, PlayerShip.ScriptNickname, StringComparison.OrdinalIgnoreCase))
        {
            return RequiredOwnerPlayer.Ship.GetId();
        }

        NpcShip? npc = FindShip(nickname);
        return npc != null ? npc.GetId() : ObjectId.None;
    }

    public MissionSolar? FindSolar(ObjectId solar)
    {
        foreach (MissionSolar entry in Solars)
        {
            if (entry.Id == solar)
            {
                return entry;
            }
        }
        return null;
    }

    public ObjectId FindSolarId(string nickname)
    {
        if (ContentPlayer.Find(OwnerClient) == null || RequiredOwnerPlayer.Ship == null)
        {
            return ObjectId.None;
        }

        ObjectId id = ObjectId.None;
        foreach (MissionSolar solar in Solars)
        {
            if (solar.Name == nickname)
            {
                id = solar.Id;
                break;
            }
        }

        if (!id.IsValid)
        {
            id = ObjectId.FromNickname(nickname);
            if (!ShipAttitudes.IsSolar(id))
            {
                id = ObjectId.None;
            }
        }
        return id;
    }

    public MissionLoot? FindLoot(ObjectId loot)
    {
        foreach (MissionLoot entry in Loots)
        {
            if (entry.Id == loot)
            {
                return entry;
            }
        }
        return null;
    }

    public ObjectId FindLootId(string nickname)
    {
        foreach (MissionLoot loot in Loots)
        {
            if (loot.Name == nickname)
            {
                return loot.Id;
            }
        }
        return ObjectId.None;
    }

    public ObjectId FindObjectId(string name)
    {
        if (ContentPlayer.Find(OwnerClient) == null || RequiredOwnerPlayer.Ship == null)
        {
            return ObjectId.None;
        }

        ObjectId objectId = FindShipId(name);
        if (!objectId.IsValid)
        {
            objectId = FindLootId(name);
        }
        if (!objectId.IsValid)
        {
            objectId = FindSolarId(name);
        }
        return objectId;
    }

    public string GetObjectName(ObjectId objectId)
    {
        string name = "";

        if (FindShip(objectId) is NpcShip ship)
        {
            name = NameLimits.Cut(ship.Nickname, NameLimits.Nickname);
        }
        else if (FindSolar(objectId) is MissionSolar solar)
        {
            name = solar.Name;
        }
        else if (ContentPlayer.Find(OwnerClient) != null)
        {
            if (RequiredOwnerPlayer.Ship != null && objectId == RequiredOwnerPlayer.Ship.Id)
            {
                name = PlayerShip.ScriptNickname;
            }
            else if (FindLoot(objectId) is MissionLoot loot)
            {
                name = loot.Name;
            }
        }
        return name;
    }

    public bool IsDockedClient(ClientId id)
    {
        return DockedClients.Contains(id);
    }

    public void SpawnFormation(MissionFormation formation)
    {
        Transform leader = formation.Transform;
        List<NpcShipInfo> created = new();

        for (int shipIndex = 0; shipIndex < formation.Ships.Count; ++shipIndex)
        {
            MissionShip ship = formation.Ships[shipIndex];
            if (!Npcs.TryGetValue(ship.NpcNickname.Id, out SpaceNpc? npc))
            {
                continue;
            }

            NpcShipInfo info = new();
            created.Add(info);
            NpcReputationInfo name = new();

            if (ship.RandomName)
            {
                VoiceInfo? voice = npc.Voice != 0 ? VoiceProperties.FindVoice(npc.Voice) : null;
                if (voice != null && voice.Has(VoiceFlags.Male))
                {
                    name.Gender = Gender.Male;
                }
                else if (voice != null && voice.Has(VoiceFlags.Female))
                {
                    name.Gender = Gender.Female;
                }
                else
                {
                    NpcNames.PickGender(npc.Affiliation, name);
                }

                NpcNames.Create(npc.Affiliation, new NpcNameInfo(), name, false);
                info.Reputation.Release();
                NpcReputation.Create(name, ref info.Reputation.Object);
            }
            else
            {
                info.Reputation.Release();
                NpcReputation.Create(npc, ref info.Reputation.Object);
            }

            info.Nickname = ship.Nickname;

            NpcShipArchetype? archetype = NpcShipArchetype.Find(npc.NpcShipArchetype.Id, NpcShipArchetypes);
            if (archetype != null)
            {
                NpcShipInfo.ApplyArchetype(info, archetype, null, null);
            }
            else if (!NpcShipInfo.SetArchetype(info, npc.NpcShipArchetype.Id))
            {
                created[^1].Delete();
                created.RemoveAt(created.Count - 1);
                continue;
            }

            info.Voice = npc.Voice;
            info.Costume = npc.Costume;

            if (NicknameId.IsNull(npc.Costume.Head) || NicknameId.IsNull(npc.Voice))
            {
                FactionProperties? properties = FactionProperties.Find(npc.Affiliation);
                if (properties != null)
                {
                    if (NicknameId.IsNull(npc.Costume.Head))
                    {
                        properties.PickCostume(name.Gender, ref info.Costume);
                    }
                    if (NicknameId.IsNull(npc.Voice))
                    {
                        properties.PickVoice((VoiceFlags)name.Gender, ref info.Voice);
                    }
                }
            }

            Transform transform = Transform.Identity;
            if (!formation.RelativePosition)
            {
                transform = formation.Transform;
            }
            else
            {
                Transform origin = Transform.Identity;
                if (string.Equals(formation.RelativeObject, PlayerShip.ScriptNickname, StringComparison.OrdinalIgnoreCase))
                {
                    if (ContentPlayer.Find(OwnerClient) != null && RequiredOwnerPlayer.Ship != null)
                    {
                        origin.Translation = RequiredOwnerPlayer.Ship.GetPosition();
                        origin.Orientation = RequiredOwnerPlayer.Ship.GetOrientation();
                    }
                }
                else if (FindShip(formation.RelativeObject) is NpcShip relativeShip)
                {
                    origin.Translation = relativeShip.GetPosition();
                    origin.Orientation = relativeShip.GetOrientation();
                }

                if (!formation.HasOrientation)
                {
                    SpaceGeometry.GetRandomPlacement(origin, formation.RelativeAngle, formation.RelativeDistance, ref transform);
                }
                else
                {
                    Vector offset = new((float)(global::System.Math.Cos(formation.RelativeAngle) * formation.RelativeDistance), 0.0f,
                        (float)(-(global::System.Math.Sin(formation.RelativeAngle) * formation.RelativeDistance)));
                    transform.Translation = origin.RotateTranslate(offset);
                }
            }

            if (ContentPlayer.Find(OwnerClient) != null)
            {
                SystemInfo? system = RequiredOwnerPlayer.GetSystem();
                if (system != null && ship.Radius > 0.0f)
                {
                    bool empty = true;
                    SpaceObjects.IsPositionEmpty(system.GetId(), transform.Translation, ship.Radius, ref empty);
                    if (!empty)
                    {
                        SpaceObjects.GetEmptyPosition(system.GetId(), transform, ship.Radius, ship.Radius,
                            NearPlacePosition, ref transform.Translation);
                    }
                }
            }

            if (shipIndex == 0)
            {
                leader.Translation = transform.Translation;
                leader.Orientation = transform.Orientation;
            }

            info.Position = transform.Translation;
            info.Orientation = transform.Orientation;
            info.CreationType = NpcCreationType.Mission;
            info.Controller = Id;
            info.Labels.Clear();
            info.Labels.AddRange(ship.Labels);
            info.DockIndex = formation.ArrivalIndex;
            info.Cargo.Clear();
            info.Cargo.AddRange(ship.Cargo);
            info.Priority = ship.ObjectListPriority;
            info.HitPoints = ship.HitPoints;

            MissionShip? record = FindMissionShip(info.Nickname);
            if (record != null)
            {
                record.Jumper = ship.Jumper;
            }

            if (ObjectLists.TryGetValue(ship.InitialObjectives.Id, out DirectiveList? objectivesValue))
            {
                info.Directives.CopyFrom(objectivesValue);
            }

            if (MetaBehaviors.TryGetValue(ship.InitialMetaBehavior.Id, out List<MetaBehaviorDefinition>? behaviorValue))
            {
                info.Directives.Clear();
                info.Behavior = (MetaBehaviorInfo)behaviorValue[0];
            }
        }

        bool failed = false;
        if (!formation.Formation.IsEmpty())
        {
            Formation? shape = Formation.Find(formation.Formation.Id);
            if (shape != null)
            {
                NpcGroups.FormUpShips(created, shape, leader);
            }
            else
            {
                failed = true;
            }
        }

        ObjectId arrivalObjectId = formation.ArrivalObjectId;
        if (formation.ArrivalObject.Length != 0)
        {
            arrivalObjectId = FindSolarId(formation.ArrivalObject);
        }

        SystemInfo? formationSystem = formation.System;
        if (formationSystem == null && ContentPlayer.Find(OwnerClient) != null)
        {
            formationSystem = RequiredOwnerPlayer.GetSystem();
        }
        if (formationSystem != null && !failed)
        {
            formationSystem.CreateShips(created, arrivalObjectId, null);
        }

        foreach (NpcShipInfo createdInfo in created)
        {
            createdInfo.Delete();
        }
    }

    public void SpawnSolar(MissionSolar solar)
    {
        if (ContentPlayer.Find(OwnerClient) == null)
        {
            return;
        }

        SystemInfo? system = RequiredOwnerPlayer.GetSystem();
        if (system == null)
        {
            return;
        }

        SpaceObjects.SolarInfo info = new();
        info.Nickname = solar.Name;
        solar.Id = ObjectId.FromNickname(info.Nickname);
        info.ArchetypeId = solar.Archetype;
        info.System = system.GetId();

        Vector position = solar.Transform.Translation;
        if (solar.Radius > 0.0f)
        {
            bool empty = true;
            SpaceObjects.IsPositionEmpty(system.GetId(), solar.Transform.Translation, solar.Radius, ref empty);
            if (!empty)
            {
                SpaceObjects.GetEmptyPosition(system.GetId(), solar.Transform, solar.Radius, solar.Radius, NearPlacePosition,
                    ref position);
            }
        }

        info.Position = position;
        info.Orientation = solar.Transform.Orientation;
        info.Loadout = solar.Loadout;
        info.Base = solar.Base;
        info.VoiceId = solar.Voice;
        info.Visit = solar.Visit;
        info.Costume = solar.Costume;

        Reputations.Alloc(ref info.Vibe, solar.Text, new FormattedText());
        Reputations.SetAffiliation(info.Vibe, solar.Faction);

        if (NicknameId.IsNull(solar.Costume.Head) || NicknameId.IsNull(solar.Voice))
        {
            FactionProperties? properties = FactionProperties.Find(solar.Faction);
            if (properties != null)
            {
                Gender gender = Gender.None;
                properties.PickGender(ref gender);
                if (NicknameId.IsNull(solar.Costume.Head))
                {
                    properties.PickCostume(gender, ref info.Costume);
                }
                if (NicknameId.IsNull(solar.Voice))
                {
                    properties.PickVoice((VoiceFlags)gender, ref info.VoiceId);
                }
            }
        }

        if (!SpaceObjects.CreateSolar(ref solar.Id, info))
        {
            return;
        }

        ShipAi.SetPersonalityParameters parameters = new();
        parameters.StateGraph = StateGraphs.GetStateGraph("NOTHING", StateGraphs.GraphType.Leader);
        parameters.DirectiveCallback = null;
        parameters.ContentCallback = null;
        if (solar.HasPilot)
        {
            parameters.PersonalityValid = true;
            parameters.Personality.CopyFrom(solar.Personality);
        }
        ShipAi.SubmitState(solar.Id, parameters);
        solar.State = MissionSolarState.InSpace;

        foreach (uint label in solar.Labels)
        {
            LabelObjects.Add(label, solar.Id);
        }
        ApplyInvulnerable(Invulnerables, solar.Name, solar.Id);
        ApplyDecloaked(DecloakedObjects, solar.Name, solar.Id);

        if (MarkedObjects.Contains(solar.Name))
        {
            Player.MarkObject(OwnerClient, solar.Id, true);
        }

        system.AddSolar(solar.Id);
    }

    public void SpawnLoot(MissionLoot loot)
    {
        if (ContentPlayer.Find(OwnerClient) == null || RequiredOwnerPlayer.GetSystem() == null)
        {
            return;
        }

        loot.Loot.System = OwnerSystem.GetId();
        loot.Loot.CanAiTractor = false;
        loot.Loot.IsMissionLoot = loot.IsMissionLoot;

        if (loot.RelativePosition)
        {
            ObjectId objectId = FindObjectId(loot.RelativeObject);
            if (!objectId.IsValid)
            {
                return;
            }

            Vector position = default;
            Matrix3 orientation = default;
            if (!SpaceObjects.GetLocation(objectId, ref position, ref orientation))
            {
                return;
            }
            loot.Loot.Position = position + loot.RelativeOffset;
        }

        if (!SpaceObjects.CreateLoot(ref loot.Id, loot.Loot))
        {
            return;
        }

        foreach (uint label in loot.Labels)
        {
            LabelObjects.Add(label, loot.Id);
        }
        ApplyInvulnerable(Invulnerables, loot.Name, loot.Id);
    }

    public void ResetSolars()
    {
        foreach (MissionSolar solar in Solars)
        {
            solar.State = MissionSolarState.NotMade;
        }

        SystemInfo? system = RequiredOwnerPlayer.GetSystem();
        if (system != null)
        {
            system.DestroySolars();
        }
    }

    public void SpawnSolar(string nickname, Transform? transform)
    {
        foreach (MissionSolar solar in Solars)
        {
            if (!string.Equals(solar.Name, nickname, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Transform saved = solar.Transform;
            if (transform is Transform place)
            {
                solar.Transform.Translation = place.Translation;
                solar.Transform.Orientation = place.Orientation;
            }
            SpawnSolar(solar);
            solar.Transform.Translation = saved.Translation;
            solar.Transform.Orientation = saved.Orientation;
        }
    }

    internal const SpaceObjects.PositionSelectionType NearJumpPosition = SpaceObjects.PositionSelectionType.CircleXY;
    internal const SpaceObjects.PositionSelectionType NearPlacePosition = SpaceObjects.PositionSelectionType.Box;
    internal const float JumpGateExitHeight = 700.0f;

    private const float JumpInNotCounting = -1.0f;

    internal static bool IsLeader(NpcShip npc)
    {
        return npc.FormationPosition == 0 || npc.Leader == -1;
    }

    internal static void ApplyInvulnerable(List<MissionInvulnerable> invulnerables, string name, ObjectId objectId)
    {
        foreach (MissionInvulnerable invulnerable in invulnerables)
        {
            if (name == invulnerable.Name)
            {
                SpaceObjects.SetInvincible(objectId, true, invulnerable.AllowPlayerDamage, invulnerable.MaxHitPointLoss);
            }
        }
    }

    internal static void ApplyDecloaked(List<string> decloaked, string name, ObjectId objectId)
    {
        foreach (string entry in decloaked)
        {
            if (name == entry)
            {
                SpaceObjects.EquipmentInfo info = new();
                info.Type = EquipmentRequest.EquipmentCloak;
                info.Activate = false;
                SpaceObjects.ActivateEquipment(objectId, info);
            }
        }
    }

    public virtual bool SetRouteObjectives(SystemInfo system, List<GuideWaypoint> path, ObjectiveList objectives, StringId firstIds, StringId laneIds, StringId pointIds, ObjectId target, ObjectiveState firstState, ObjectiveState laneState, ObjectiveState pointState, bool afterFirst)
    {
        int firstNavIndex = 0;
        while (firstNavIndex < objectives.Count && objectives[firstNavIndex].GetObjectiveType() != MissionObjectiveType.Object)
        {
            ++firstNavIndex;
        }
        int navEndIndex = firstNavIndex;
        while (navEndIndex < objectives.Count && objectives[navEndIndex].GetObjectiveType() == MissionObjectiveType.Object)
        {
            ++navEndIndex;
        }

        if (path.Count == 0)
        {
            if (firstNavIndex == objectives.Count)
            {
                return false;
            }
            objectives.DeleteRange(firstNavIndex, navEndIndex);
            return true;
        }

        if (firstNavIndex != objectives.Count)
        {
            GuideWaypoint start = path[0];
            Vector position = start.Kind == GuideWaypointKind.StraightFlight ? start.End : start.Start;
            if (position.Equal(((ObjectObjective)objectives[firstNavIndex]).Marker.Position, 1.0f))
            {
                return false;
            }
            objectives.DeleteRange(firstNavIndex, navEndIndex);
        }

        int insertIndex = afterFirst && objectives.Count > 0 ? 1 : 0;

        SystemId destinationSystem = system.GetId();
        if (target != ObjectId.None && !SystemPaths.GetJumpDestination(system.GetId(), target, ref destinationSystem))
        {
            destinationSystem = system.GetId();
        }

        ObjectObjective InsertNavObjective()
        {
            ObjectObjective objective = new(this);
            objectives.Insert(insertIndex++, objective);
            return objective;
        }

        void PlaceNavObjective(ObjectObjective objective, in Vector position)
        {
            objective.System = destinationSystem;
            objective.Marker.IdsName = FormattedStringIds.IdsSpace;
            objective.Marker.Position = position;
            objective.Marker.System = system.GetId();
        }

        for (int index = 0; index < path.Count; index++)
        {
            GuideWaypoint waypoint = path[index];
            ObjectObjective objective = InsertNavObjective();

            if (waypoint.Kind == GuideWaypointKind.TradeLane)
            {
                if (index == 0)
                {
                    objective.SetState(firstState);
                    objective.TextId = firstIds;
                }
                else
                {
                    objective.SetState(laneState);
                    objective.TextId = laneIds;
                }

                int reputation = -1;
                SpaceObjects.GetReputation(waypoint.StartRing, ref reputation);
                objective.Reputation = reputation;
                PlaceNavObjective(objective, waypoint.Start);

                ObjectObjective exit = InsertNavObjective();
                reputation = -1;
                SpaceObjects.GetReputation(waypoint.EndRing, ref reputation);
                exit.SetState(laneState);
                exit.TextId = laneIds;
                exit.Reputation = reputation;
                PlaceNavObjective(exit, waypoint.End);
            }
            else if (waypoint.Kind == GuideWaypointKind.StraightFlight)
            {
                int reputation = -1;
                if (target != ObjectId.None)
                {
                    SpaceObjects.GetReputation(target, ref reputation);
                }
                objective.SetState(pointState);
                objective.TextId = pointIds;
                objective.Reputation = reputation;
                PlaceNavObjective(objective, waypoint.End);
            }
        }
        return true;
    }
}
