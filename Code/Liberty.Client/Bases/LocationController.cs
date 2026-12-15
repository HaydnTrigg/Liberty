using System;
using System.Collections.Generic;
using Liberty.Client.Screens;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Bases;

public class LocationController
{
    public List<LocationBaseEntry> Bases = [];

    public Dictionary<RoomId, LocationRoomEntry> RoomMap = [];

    public Dictionary<BaseId, LocationBaseEntry> BaseMap = [];

    public BaseId CurrentBase;

    public RoomId CurrentRoom;

    public LocationRoomEntry? CurrentRoomEntry;

    public RoomId PendingLocation;

    public bool PendingSounds;

    public float PendingElapsed;

    public float PendingDelay;

    public ObjectId BaseObject;

    public bool BaseEntered;

    public bool ChangingLocation;

    public bool Offline;

    public LocationController()
    {
        BaseObject = ObjectId.None;
        BaseEntered = false;
        Offline = false;
        Reset();
    }

    public void Reset()
    {
        CurrentBase = BaseId.None;
        CurrentRoom = RoomId.None;
        CurrentRoomEntry = null;
        PendingLocation = RoomId.None;
        PendingSounds = false;
        PendingElapsed = 0.0f;
        PendingDelay = 0.0f;
        ChangingLocation = false;
    }

    public void RefreshInventory()
    {
        (WindowManager.Find("NN_Inventory") as NeuroNetInventory)?.GoodsChanged();
    }

    public void ForceReleaseRoom(LocationRoomEntry entry)
    {
        RoomId location = entry.RoomData.RoomId;
        LocationRoomEntry roomEntry = RequireRoom(location);
        if (roomEntry.ReferenceCount > 0)
        {
            ReleaseRoom(location);
            roomEntry.ReferenceCount = 0;
        }
    }

    public void ForceReleaseBase(BaseId baseId)
    {
        LocationBaseEntry entry = RequireBase(baseId);
        if (entry.ReferenceCount > 0)
        {
            ReleaseBase(baseId);
            entry.ReferenceCount = 0;
        }
    }

    public void Shutdown()
    {
        foreach (LocationBaseEntry entry in Bases)
        {
            foreach (LocationRoomEntry roomEntry in entry.Rooms)
            {
                ForceReleaseRoom(roomEntry);
            }
            ForceReleaseBase(entry.BaseData.GetBaseId());
        }
        Bases.Clear();
        RoomMap.Clear();
        BaseMap.Clear();
        NavBar.Close();
    }

    public void Startup()
    {
        foreach (BaseData baseData in BaseDataList.Required.Bases)
        {
            LocationBaseEntry entry = new() { BaseData = baseData };
            entry.State = null;
            entry.ReferenceCount = 0;
            foreach (RoomData roomData in baseData.RoomDataList)
            {
                LocationRoomEntry roomEntry = new() { RoomData = roomData };
                roomEntry.State = null;
                roomEntry.Control = null;
                roomEntry.ReferenceCount = 0;
                entry.Rooms.Add(roomEntry);
            }
            Bases.Add(entry);
        }

        foreach (LocationBaseEntry entry in Bases)
        {
            BaseMap.TryAdd(entry.BaseData.GetBaseId(), entry);
            foreach (LocationRoomEntry roomEntry in entry.Rooms)
            {
                RoomMap.TryAdd(roomEntry.RoomData.RoomId, roomEntry);
            }
        }
    }

    public void Update(float deltaTime)
    {
        if (PendingLocation.IsValid)
        {
            PendingElapsed += deltaTime;
            if (PendingElapsed >= PendingDelay)
            {
                GoToLocation(PendingLocation);
                if (PendingSounds)
                {
                    PlayRoomSounds(PendingLocation);
                }
                PendingLocation = RoomId.None;
                PendingSounds = false;
            }
        }
    }

    public LocationBaseEntry? FindBase(BaseId baseId)
    {
        if (BaseMap.TryGetValue(baseId, out LocationBaseEntry? entry))
        {
            return entry;
        }
        GameLog.Error($"Could not find base id {baseId}");
        return null;
    }

    public LocationRoomEntry? FindRoom(RoomId location)
    {
        if (RoomMap.TryGetValue(location, out LocationRoomEntry? entry))
        {
            return entry;
        }
        GameLog.Error($"Could not find location id {location}");
        return null;
    }

    public LocationBaseEntry RequireBase(BaseId baseId)
    {
        return FindBase(baseId) ?? throw new InvalidOperationException("There is no such base.");
    }

    public LocationRoomEntry RequireRoom(RoomId location)
    {
        return FindRoom(location) ?? throw new InvalidOperationException("There is no such location.");
    }

    public LocationBaseState RequireBaseState(BaseId baseId)
    {
        return BaseState(baseId) ?? throw new InvalidOperationException("The base is not acquired.");
    }

    public LocationRoomState RequireRoomState(RoomId location)
    {
        return RoomState(location) ?? throw new InvalidOperationException("The room is not acquired.");
    }

    public LocationMarket RequireMarket(BaseId baseId)
    {
        return GetMarket(baseId) ?? throw new InvalidOperationException("The base is not acquired.");
    }

    public RoomObject RequiredCurrentRoom => GetCurrentRoom() ?? throw new InvalidOperationException("The player is in no room.");

    public BaseData RequiredCurrentBaseData => GetCurrentBaseData() ?? throw new InvalidOperationException("The player is at no base.");

    public LocationBaseState? BaseState(BaseId baseId)
    {
        LocationBaseEntry? entry = FindBase(baseId);
        return entry != null ? entry.State : null;
    }

    public LocationRoomState? RoomState(RoomId location)
    {
        LocationRoomEntry? entry = FindRoom(location);
        return entry != null ? entry.State : null;
    }

    public LocationBaseEntry? FindLocationBase(RoomId location)
    {
        RoomData? roomData = BaseDataList.Required.GetUnloadedRoomData(location);
        if (roomData != null)
        {
            return FindBase(roomData.BaseId);
        }
        GameLog.Error($"Could not find location {location}");
        return null;
    }

    public void DereferenceRoom(RoomId location)
    {
        LocationRoomEntry? entry = FindRoom(location);
        if (entry != null && --entry.ReferenceCount == 0)
        {
            ReleaseRoom(location);
        }
    }

    public void AcquireBase(BaseId baseId)
    {
        LocationBaseEntry entry = RequireBase(baseId);
        BaseData baseData = entry.BaseData;
        entry.State = new LocationBaseState();
        foreach (LocationRoomEntry roomEntry in entry.Rooms)
        {
            roomEntry.RoomData.Load();
        }
        if (Offline)
        {
            return;
        }

        LocationBaseState state = entry.State;
        state.Missions.Reset();
        state.News.Reset();
        if (ClientMain.HasServer)
        {
            ClientMain.Server.BaseInfoRequest(baseId, Player.ClientId, true);
        }
        if (!state.Missions.Synchronize() || !state.News.Synchronize())
        {
            SynchronizationFailed();
            return;
        }

        int count = state.News.Count();
        if (count > 0)
        {
            state.News.RequireRecordAt(GameRandom.Next(count)).GetKey();
        }
        state.Market.Init(baseData.GetPriceVariance(), null);

        BaseObject = FindBaseObject(baseId);
        if (BaseObject != ObjectId.None)
        {
            VisitState visited = default;
            Player.GetVisitedState(BaseObject.Value, ref visited);
            visited |= VisitState.Infocard | VisitState.Commodities | VisitState.Equipment | VisitState.Ships;
            Player.SetVisitedState(BaseObject.Value, visited, true);
        }
        NeuroNetStoryStar.ForgetLastObjective();
    }

    public void ReleaseBase(BaseId baseId)
    {
        LocationBaseEntry entry = RequireBase(baseId);
        if (!Offline && ClientMain.HasServer)
        {
            ClientMain.Server.BaseInfoRequest(baseId, Player.ClientId, false);
        }
        entry.State = null;
    }

    public void AcquireRoom(RoomId location)
    {
        LocationRoomEntry entry = RequireRoom(location);
        BaseId baseId = RequireBase(entry.RoomData.BaseId).BaseData.GetBaseId();
        entry.State = new LocationRoomState();
        entry.State.Characters.Reset();
        entry.State.Behaviors.Reset();
        entry.State.Ambients.Reset();
        if (!Offline && ClientMain.HasServer)
        {
            ClientMain.Server.LocationInfoRequest(location, Player.ClientId, true);
        }
        entry.Control = new RoomObject();
        entry.Control.Init(baseId, location);
        if (!Offline)
        {
            if (!entry.State.Characters.Synchronize() || !entry.State.Behaviors.Synchronize()
                || !entry.State.Ambients.Synchronize())
            {
                SynchronizationFailed();
                return;
            }
        }
        entry.Control.Enter();
        NavBar.Open();
    }

    public void ReleaseRoom(RoomId location)
    {
        LocationRoomEntry entry = RequireRoom(location);
        if (!Offline && ClientMain.HasServer)
        {
            ClientMain.Server.LocationInfoRequest(location, Player.ClientId, false);
        }
        entry.Control?.Delete();
        entry.Control = null;
        entry.State = null;
    }

    public BaseData? GetBaseData(BaseId baseId)
    {
        LocationBaseEntry? entry = FindBase(baseId);
        return entry != null ? entry.BaseData : null;
    }

    public bool IsRoomLoaded(RoomId location)
    {
        RoomData? roomData = GetRoomData(location);
        return roomData != null && roomData.Loaded;
    }

    public RoomData? GetRoomData(RoomId location)
    {
        LocationRoomEntry? entry = FindRoom(location);
        return entry != null ? entry.RoomData : null;
    }

    public RoomObject? GetCurrentRoom()
    {
        if (CurrentRoom.IsValid)
        {
            return RequireRoom(CurrentRoom).Control;
        }
        return null;
    }

    public RoomId LocationId(BaseId baseId, string? roomName)
    {
        return BaseData.MakeLocationId(baseId, roomName);
    }

    public LocationMarket? GetMarket(BaseId baseId)
    {
        LocationBaseState? state = BaseState(baseId);
        return state != null ? state.Market : null;
    }

    public void SetStartRoom(BaseId baseId, RoomId startRoom)
    {
        LocationBaseState? state = BaseState(baseId);
        if (state != null)
        {
            state.StartRoom = startRoom;
        }
    }

    public MirrorDatabase<NewsBroadcastProperties> GetNews(BaseId baseId)
    {
        LocationBaseState state = BaseState(baseId)
            ?? throw new InvalidOperationException("The player is not at the base.");
        return state.News;
    }

    public void UpdateNewsBroadcast(NewsBroadcastProperties news)
    {
        LocationBaseState? state = BaseState(news.Base);
        if (state != null)
        {
            state.News.Update(news);
        }
    }

    public void DestroyNewsBroadcast(BaseId baseId, uint key)
    {
        LocationBaseState? state = BaseState(baseId);
        if (state != null)
        {
            state.News.Destroy(key);
        }
    }

    public void CompleteNewsBroadcastList(BaseId baseId)
    {
        LocationBaseState? state = BaseState(baseId);
        if (state != null)
        {
            state.News.Complete();
        }
    }

    public MirrorDatabase<MissionVendorProperties> GetMissions(BaseId baseId)
    {
        LocationBaseState state = BaseState(baseId)
            ?? throw new InvalidOperationException("The player is not at the base.");
        return state.Missions;
    }

    public void UpdateMissionComputer(MissionVendorProperties mission)
    {
        LocationBaseState? state = BaseState(mission.Base);
        if (state != null)
        {
            state.Missions.Update(mission);
        }
    }

    public void DestroyMissionComputer(BaseId baseId, uint key)
    {
        LocationBaseState? state = BaseState(baseId);
        if (state != null)
        {
            state.Missions.Destroy(key);
        }
    }

    public void CompleteMissionComputerList(BaseId baseId)
    {
        LocationBaseState? state = BaseState(baseId);
        if (state != null)
        {
            state.Missions.Complete();
        }
    }

    public MirrorDatabase<CharacterProperties>? GetCharacters(RoomId location)
    {
        LocationRoomState? state = RoomState(location);
        return state != null ? state.Characters : null;
    }

    public void UpdateCharacter(CharacterProperties character)
    {
        LocationRoomEntry? entry = FindRoom(character.Room);
        if (entry == null)
        {
            return;
        }
        if (entry.State != null)
        {
            entry.State.Characters.Update(character);
        }
        if (entry.Control != null)
        {
            entry.Control.UpdateCharacter(character);
        }
    }

    public void CompleteCharacterList(RoomId location)
    {
        LocationRoomState? state = RoomState(location);
        if (state != null)
        {
            state.Characters.Complete();
        }
    }

    public MirrorDatabase<ScriptBehavior>? GetScriptBehaviors(RoomId location)
    {
        LocationRoomState? state = RoomState(location);
        return state != null ? state.Behaviors : null;
    }

    public void UpdateScriptBehavior(ScriptBehavior behavior)
    {
        LocationRoomState? state = RoomState(behavior.Room);
        if (state != null)
        {
            state.Behaviors.Update(behavior);
        }
    }

    public void DestroyScriptBehavior(RoomId location, uint key)
    {
        LocationRoomState? state = RoomState(location);
        if (state != null)
        {
            state.Behaviors.Destroy(key);
        }
    }

    public void CompleteScriptBehaviorList(RoomId location)
    {
        LocationRoomState? state = RoomState(location);
        if (state != null)
        {
            state.Behaviors.Complete();
        }
    }

    public MirrorDatabase<AmbientScriptProperties>? GetAmbientScripts(RoomId location)
    {
        LocationRoomState? state = RoomState(location);
        return state != null ? state.Ambients : null;
    }

    public void UpdateAmbientScript(AmbientScriptProperties script)
    {
        LocationRoomState? state = RoomState(script.Room);
        if (state != null)
        {
            state.Ambients.Update(script);
        }
    }

    public void DestroyAmbientScript(RoomId location, uint key)
    {
        LocationRoomState? state = RoomState(location);
        if (state != null)
        {
            state.Ambients.Destroy(key);
        }
    }

    public void CompleteAmbientScriptList(RoomId location)
    {
        LocationRoomState? state = RoomState(location);
        if (state != null)
        {
            state.Ambients.Complete();
        }
    }

    public void EnterBaseAtStart(BaseId baseId)
    {
        LocationBaseEntry? entry = FindBase(baseId);
        if (entry == null)
        {
            return;
        }
        EnterBase(baseId);
        RoomId start = RequireBaseState(baseId).StartRoom;
        if (start == RoomId.None)
        {
            if (ClientMain.HasServer)
            {
                GameLog.Warning("Failed to get start location");
            }
            start = entry.BaseData.GetStartLocation();
        }
        PlayRoomSounds(start);
        GoToLocation(start);
    }

    public void LeaveBase(BaseId baseId)
    {
        if (CurrentRoom.IsValid)
        {
            LeaveRoom(CurrentRoom);
        }
        LocationBaseEntry? entry = FindBase(baseId);
        if (entry != null && --entry.ReferenceCount == 0)
        {
            ReleaseBase(baseId);
        }
        if (!Offline && ClientMain.HasServer)
        {
            ClientMain.Server.BaseExit(baseId, Player.ClientId);
        }
        CurrentBase = BaseId.None;
        NavBar.Close();
    }

    public void LeaveCurrentBase()
    {
        if (CurrentBase.IsValid)
        {
            LeaveBase(CurrentBase);
        }
    }

    public void EnterBase(BaseId baseId)
    {
        LocationBaseEntry? entry = FindBase(baseId);
        if (entry == null)
        {
            return;
        }
        CurrentBase = baseId;
        if (!Offline && ClientMain.HasServer)
        {
            ClientMain.Server.BaseEnter(baseId, Player.ClientId);
        }
        if (entry.ReferenceCount == 0)
        {
            AcquireBase(baseId);
        }
        entry.ReferenceCount++;
    }

    public BaseData? GetCurrentBaseData()
    {
        return GetBaseData(CurrentBase);
    }

    public BaseId LocationBaseId(RoomId location)
    {
        if (location != RoomId.None)
        {
            LocationBaseEntry? entry = FindLocationBase(location);
            if (entry != null)
            {
                return entry.BaseData.GetBaseId();
            }
        }
        return BaseId.None;
    }

    public void GoToLocation(RoomId location)
    {
        LocationRoomEntry? entry = FindRoom(location);
        if (entry == null)
        {
            return;
        }
        ChangingLocation = true;
        BaseId fromBase = LocationBaseId(CurrentRoom);
        BaseId toBase = LocationBaseId(location);
        if (fromBase != BaseId.None && toBase != BaseId.None && fromBase != toBase)
        {
            LeaveBase(fromBase);
            EnterBase(toBase);
            Player.SetBase(toBase);
            Player.SetLocation(location);
            MissionBriefing.SetBase(toBase);
        }
        else if (CurrentRoom.IsValid)
        {
            LeaveRoom(CurrentRoom);
        }

        CurrentRoom = location;
        FindLocationBase(location);
        CurrentRoomEntry = entry;
        PendingElapsed = 0.0f;
        PendingDelay = 0.0f;
        if (!Offline && ClientMain.HasServer)
        {
            ClientMain.Server.LocationEnter(location, Player.ClientId);
        }

        if (entry.ReferenceCount == 0)
        {
            AcquireRoom(CurrentRoom);
        }
        entry.ReferenceCount++;
        ChangingLocation = false;
    }

    public void LeaveRoom(RoomId location)
    {
        NeuroNetArrivalText.CloseWindow();
        DereferenceRoom(CurrentRoom);
        if (!Offline && ClientMain.HasServer)
        {
            ClientMain.Server.LocationExit(location, Player.ClientId);
        }
        CurrentRoom = RoomId.None;
        CurrentRoomEntry = null;
        RefreshInventory();
    }

    public void GoToLocationLater(RoomId location, float seconds, bool playSounds)
    {
        PendingLocation = location;
        PendingSounds = playSounds;
        PendingElapsed = 0.0f;
        PendingDelay = seconds;
    }

    public void PlayRoomSounds(RoomId location)
    {
        RoomData? roomData = GetRoomData(location);
        if (roomData == null)
        {
            return;
        }
        IdString music = roomData.Music;
        IdString ambience = roomData.AmbientSound;
        if (!BaseEntered)
        {
            if (!roomData.MusicLooped)
            {
                music.Clear();
            }
            if (!roomData.AmbientSoundLooped)
            {
                ambience.Clear();
            }
        }
        Sound.PlayMusic(music, roomData.MusicLooped, -1.0f);
        Sound.PlayAmbience(ambience, roomData.AmbientSoundLooped, -1.0f);
        BaseEntered = false;
        float fade = ScriptSequenceController.DefaultFadeTime();
        ScriptSequenceController.Instance.SetVolume(Sound.Silence);
        ScriptSequenceController.Instance.FadeVolume(0.0f, fade);
    }

    public void DrawCurrentRoom()
    {
        if (CurrentRoomEntry != null && CurrentRoomEntry.Control != null)
        {
            CurrentRoomEntry.Control.DrawRoom();
        }
    }

    public StringId GetBaseName()
    {
        BaseData? baseData = GetCurrentBaseData();
        if (baseData == null)
        {
            return StringId.None;
        }
        Universe.Base? universeBase = Universe.GetBase(baseData.GetBaseId());
        if (universeBase == null)
        {
            return StringId.None;
        }
        return universeBase.GetName();
    }

    public ObjectId GetBaseObject()
    {
        return BaseObject;
    }

    public static LocationController Instance = new LocationController();

    public static RoomObject? GetRoom()
    {
        if (Instance.CurrentRoom.IsValid)
        {
            return Instance.RequireRoom(Instance.CurrentRoom).Control;
        }
        return null;
    }

    public static BaseCamera? GetCamera()
    {
        RoomObject? room = GetRoom();
        if (room == null)
        {
            return null;
        }
        return room.GetCamera();
    }

    internal static void SynchronizationFailed()
    {
        if (GameMode.IsSinglePlayer())
        {
            ClientMain.RequestReturnToIntro();
        }
        else
        {
            ClientMain.ServerConnectionLost = true;
        }
    }

    internal static ObjectId FindBaseObject(BaseId baseId)
    {
        if (ClientMain.HasServer)
        {
            Universe.StarSystem system = Universe.RequireSystem(Player.GetSystem());
            Universe.StarSystem.SystemObject @object = new();
            uint objectCount = system.GetObjectCount();
            for (uint objectIndex = 0; objectIndex < objectCount; objectIndex++)
            {
                if (system.GetObject((int)objectIndex, @object) && @object.BaseId == baseId)
                {
                    return new ObjectId(NicknameId.Create(@object.Nickname));
                }
            }
        }
        return ObjectId.None;
    }
}
