using System.Collections.Generic;
using Liberty.Client.Screens;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Bases;

public class LocationController
{
    public List<LocationBaseEntry> Bases = [];

    public Dictionary<uint, LocationRoomEntry> RoomMap = [];

    public Dictionary<uint, LocationBaseEntry> BaseMap = [];

    public uint CurrentBase;

    public uint CurrentRoom;

    public LocationRoomEntry? CurrentRoomEntry;

    public uint PendingLocation;

    public bool PendingSounds;

    public float PendingElapsed;

    public float PendingDelay;

    public uint BaseObject;

    public bool BaseEntered;

    public bool ChangingLocation;

    public bool Offline;

    public LocationController()
    {
        BaseObject = 0;
        BaseEntered = false;
        Offline = false;
        Reset();
    }

    public void Reset()
    {
        CurrentBase = 0;
        CurrentRoom = 0;
        CurrentRoomEntry = null;
        PendingLocation = 0;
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
        uint location = entry.RoomData!.RoomId;
        LocationRoomEntry? roomEntry = FindRoom(location);
        if (roomEntry!.ReferenceCount > 0)
        {
            ReleaseRoom(location);
            roomEntry.ReferenceCount = 0;
        }
    }

    public void ForceReleaseBase(uint baseId)
    {
        LocationBaseEntry? entry = FindBase(baseId);
        if (entry!.ReferenceCount > 0)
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
            ForceReleaseBase(entry.BaseData!.GetBaseId());
        }
        Bases.Clear();
        RoomMap.Clear();
        BaseMap.Clear();
        NavBar.Close();
    }

    public void Startup()
    {
        foreach (BaseData? baseData in BaseDataList.Get()!.Bases)
        {
            LocationBaseEntry entry = new();
            entry.BaseData = baseData;
            entry.State = null;
            entry.ReferenceCount = 0;
            foreach (RoomData? roomData in baseData!.RoomDataList)
            {
                LocationRoomEntry roomEntry = new();
                roomEntry.RoomData = roomData;
                roomEntry.State = null;
                roomEntry.Control = null;
                roomEntry.ReferenceCount = 0;
                entry.Rooms.Add(roomEntry);
            }
            Bases.Add(entry);
        }

        foreach (LocationBaseEntry entry in Bases)
        {
            BaseMap.TryAdd(entry.BaseData!.GetBaseId(), entry);
            foreach (LocationRoomEntry roomEntry in entry.Rooms)
            {
                RoomMap.TryAdd(roomEntry.RoomData!.RoomId, roomEntry);
            }
        }
    }

    public void Update(float deltaTime)
    {
        if (!NicknameId.IsNull(PendingLocation))
        {
            PendingElapsed += deltaTime;
            if (PendingElapsed >= PendingDelay)
            {
                GoToLocation(PendingLocation);
                if (PendingSounds)
                {
                    PlayRoomSounds(PendingLocation);
                }
                PendingLocation = 0;
                PendingSounds = false;
            }
        }
    }

    public LocationBaseEntry? FindBase(uint baseId)
    {
        if (BaseMap.TryGetValue(baseId, out LocationBaseEntry? entry))
        {
            return entry;
        }
        GameLog.Error($"Could not find base id {baseId}");
        return null;
    }

    public LocationRoomEntry? FindRoom(uint location)
    {
        if (RoomMap.TryGetValue(location, out LocationRoomEntry? entry))
        {
            return entry;
        }
        GameLog.Error($"Could not find location id {location}");
        return null;
    }

    public LocationBaseState? BaseState(uint baseId)
    {
        LocationBaseEntry? entry = FindBase(baseId);
        return entry != null ? entry.State : null;
    }

    public LocationRoomState? RoomState(uint location)
    {
        LocationRoomEntry? entry = FindRoom(location);
        return entry != null ? entry.State : null;
    }

    public LocationBaseEntry? FindLocationBase(uint location)
    {
        RoomData? roomData = BaseDataList.Get()!.GetUnloadedRoomData(location);
        if (roomData != null)
        {
            return FindBase(roomData.BaseId);
        }
        GameLog.Error($"Could not find location {location}");
        return null;
    }

    public void DereferenceRoom(uint location)
    {
        LocationRoomEntry? entry = FindRoom(location);
        if (entry != null && --entry.ReferenceCount == 0)
        {
            ReleaseRoom(location);
        }
    }

    public void AcquireBase(uint baseId)
    {
        LocationBaseEntry? entry = FindBase(baseId);
        BaseData? baseData = entry!.BaseData;
        entry.State = new LocationBaseState();
        foreach (LocationRoomEntry roomEntry in entry.Rooms)
        {
            roomEntry.RoomData!.Load();
        }
        if (Offline)
        {
            return;
        }

        LocationBaseState state = entry.State;
        state.Missions.Reset();
        state.News.Reset();
        if (ClientMain.Server != null)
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
            state.News.RecordAt(GameRandom.Next(count))!.GetKey();
        }
        state.Market.Init(baseData!.GetPriceVariance(), null);

        BaseObject = FindBaseObject(baseId);
        if (BaseObject != 0)
        {
            VisitFlags visited = VisitFlags.None;
            Player.GetVisitedState(BaseObject, ref visited);
            visited |= VisitFlags.Infocard | VisitFlags.Commodities | VisitFlags.Equipment | VisitFlags.Ships;
            Player.SetVisitedState(BaseObject, visited, true);
        }
        NeuroNetStoryStar.ForgetLastObjective();
    }

    public void ReleaseBase(uint baseId)
    {
        LocationBaseEntry? entry = FindBase(baseId);
        if (!Offline && ClientMain.Server != null)
        {
            ClientMain.Server.BaseInfoRequest(baseId, Player.ClientId, false);
        }
        entry.State = null;
    }

    public void AcquireRoom(uint location)
    {
        LocationRoomEntry? entry = FindRoom(location);
        uint baseId = FindBase(entry!.RoomData!.BaseId)!.BaseData!.GetBaseId();
        entry.State = new LocationRoomState();
        entry.State.Characters.Reset();
        entry.State.Behaviors.Reset();
        entry.State.Ambients.Reset();
        if (!Offline && ClientMain.Server != null)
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

    public void ReleaseRoom(uint location)
    {
        LocationRoomEntry? entry = FindRoom(location);
        if (!Offline && ClientMain.Server != null)
        {
            ClientMain.Server.LocationInfoRequest(location, Player.ClientId, false);
        }
        entry!.Control?.Delete();
        entry.Control = null;
        entry.State = null;
    }

    public BaseData? GetBaseData(uint baseId)
    {
        LocationBaseEntry? entry = FindBase(baseId);
        return entry != null ? entry.BaseData : null;
    }

    public bool IsRoomLoaded(uint location)
    {
        RoomData? roomData = GetRoomData(location);
        return roomData != null && roomData.Loaded;
    }

    public RoomData? GetRoomData(uint location)
    {
        LocationRoomEntry? entry = FindRoom(location);
        return entry != null ? entry.RoomData : null;
    }

    public RoomObject? GetCurrentRoom()
    {
        if (!NicknameId.IsNull(CurrentRoom))
        {
            return FindRoom(CurrentRoom)!.Control;
        }
        return null;
    }

    public uint LocationId(uint baseId, string? roomName)
    {
        return BaseData.MakeLocationId(baseId, roomName);
    }

    public LocationMarket? GetMarket(uint baseId)
    {
        LocationBaseState? state = BaseState(baseId);
        return state != null ? state.Market : null;
    }

    public void SetStartRoom(uint baseId, uint startRoom)
    {
        LocationBaseState? state = BaseState(baseId);
        if (state != null)
        {
            state.StartRoom = startRoom;
        }
    }

    public MirrorDatabase<NewsBroadcastProperties>? GetNews(uint baseId)
    {
        LocationBaseState? state = BaseState(baseId);
        return state != null ? state.News : null;
    }

    public void UpdateNewsBroadcast(NewsBroadcastProperties news)
    {
        LocationBaseState? state = BaseState(news.Base);
        if (state != null)
        {
            state.News.Update(news);
        }
    }

    public void DestroyNewsBroadcast(uint baseId, uint key)
    {
        LocationBaseState? state = BaseState(baseId);
        if (state != null)
        {
            state.News.Destroy(key);
        }
    }

    public void CompleteNewsBroadcastList(uint baseId)
    {
        LocationBaseState? state = BaseState(baseId);
        if (state != null)
        {
            state.News.Complete();
        }
    }

    public MirrorDatabase<MissionVendorProperties>? GetMissions(uint baseId)
    {
        LocationBaseState? state = BaseState(baseId);
        return state != null ? state.Missions : null;
    }

    public void UpdateMissionComputer(MissionVendorProperties mission)
    {
        LocationBaseState? state = BaseState(mission.Base);
        if (state != null)
        {
            state.Missions.Update(mission);
        }
    }

    public void DestroyMissionComputer(uint baseId, uint key)
    {
        LocationBaseState? state = BaseState(baseId);
        if (state != null)
        {
            state.Missions.Destroy(key);
        }
    }

    public void CompleteMissionComputerList(uint baseId)
    {
        LocationBaseState? state = BaseState(baseId);
        if (state != null)
        {
            state.Missions.Complete();
        }
    }

    public MirrorDatabase<CharacterProperties>? GetCharacters(uint location)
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

    public void CompleteCharacterList(uint location)
    {
        LocationRoomState? state = RoomState(location);
        if (state != null)
        {
            state.Characters.Complete();
        }
    }

    public MirrorDatabase<ScriptBehavior>? GetScriptBehaviors(uint location)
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

    public void DestroyScriptBehavior(uint location, uint key)
    {
        LocationRoomState? state = RoomState(location);
        if (state != null)
        {
            state.Behaviors.Destroy(key);
        }
    }

    public void CompleteScriptBehaviorList(uint location)
    {
        LocationRoomState? state = RoomState(location);
        if (state != null)
        {
            state.Behaviors.Complete();
        }
    }

    public MirrorDatabase<AmbientScriptProperties>? GetAmbientScripts(uint location)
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

    public void DestroyAmbientScript(uint location, uint key)
    {
        LocationRoomState? state = RoomState(location);
        if (state != null)
        {
            state.Ambients.Destroy(key);
        }
    }

    public void CompleteAmbientScriptList(uint location)
    {
        LocationRoomState? state = RoomState(location);
        if (state != null)
        {
            state.Ambients.Complete();
        }
    }

    public void EnterBaseAtStart(uint baseId)
    {
        LocationBaseEntry? entry = FindBase(baseId);
        if (entry == null)
        {
            return;
        }
        EnterBase(baseId);
        uint start = entry.State!.StartRoom;
        if (start == 0)
        {
            if (ClientMain.Server != null)
            {
                GameLog.Warning("Failed to get start location");
            }
            start = entry.BaseData!.GetStartLocation();
        }
        PlayRoomSounds(start);
        GoToLocation(start);
    }

    public void LeaveBase(uint baseId)
    {
        if (!NicknameId.IsNull(CurrentRoom))
        {
            LeaveRoom(CurrentRoom);
        }
        LocationBaseEntry? entry = FindBase(baseId);
        if (entry != null && --entry.ReferenceCount == 0)
        {
            ReleaseBase(baseId);
        }
        if (!Offline && ClientMain.Server != null)
        {
            ClientMain.Server.BaseExit(baseId, Player.ClientId);
        }
        CurrentBase = 0;
        NavBar.Close();
    }

    public void LeaveCurrentBase()
    {
        if (!NicknameId.IsNull(CurrentBase))
        {
            LeaveBase(CurrentBase);
        }
    }

    public void EnterBase(uint baseId)
    {
        LocationBaseEntry? entry = FindBase(baseId);
        if (entry == null)
        {
            return;
        }
        CurrentBase = baseId;
        if (!Offline && ClientMain.Server != null)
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

    public uint LocationBaseId(uint location)
    {
        if (location != 0)
        {
            LocationBaseEntry? entry = FindLocationBase(location);
            if (entry != null)
            {
                return entry.BaseData!.GetBaseId();
            }
        }
        return 0;
    }

    public void GoToLocation(uint location)
    {
        LocationRoomEntry? entry = FindRoom(location);
        if (entry == null)
        {
            return;
        }
        ChangingLocation = true;
        uint fromBase = LocationBaseId(CurrentRoom);
        uint toBase = LocationBaseId(location);
        if (fromBase != 0 && toBase != 0 && fromBase != toBase)
        {
            LeaveBase(fromBase);
            EnterBase(toBase);
            Player.SetBase(toBase);
            Player.SetLocation(location);
            MissionBriefing.SetBase(toBase);
        }
        else if (!NicknameId.IsNull(CurrentRoom))
        {
            LeaveRoom(CurrentRoom);
        }

        CurrentRoom = location;
        FindLocationBase(location);
        CurrentRoomEntry = entry;
        PendingElapsed = 0.0f;
        PendingDelay = 0.0f;
        if (!Offline && ClientMain.Server != null)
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

    public void LeaveRoom(uint location)
    {
        NeuroNetArrivalText.CloseWindow();
        DereferenceRoom(CurrentRoom);
        if (!Offline && ClientMain.Server != null)
        {
            ClientMain.Server.LocationExit(location, Player.ClientId);
        }
        CurrentRoom = 0;
        CurrentRoomEntry = null;
        RefreshInventory();
    }

    public void GoToLocationLater(uint location, float seconds, bool playSounds)
    {
        PendingLocation = location;
        PendingSounds = playSounds;
        PendingElapsed = 0.0f;
        PendingDelay = seconds;
    }

    public void PlayRoomSounds(uint location)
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
        ScriptSequenceController.Instance.SetVolume(-96.0f);
        ScriptSequenceController.Instance.FadeVolume(0.0f, fade);
    }

    public void DrawCurrentRoom()
    {
        if (CurrentRoomEntry != null && CurrentRoomEntry.Control != null)
        {
            CurrentRoomEntry.Control.DrawRoom();
        }
    }

    public uint GetBaseName()
    {
        BaseData? baseData = GetCurrentBaseData();
        if (baseData == null)
        {
            return 0;
        }
        Universe.Base? universeBase = Universe.GetBase(baseData.GetBaseId());
        if (universeBase == null)
        {
            return 0;
        }
        return universeBase.GetName();
    }

    public uint GetBaseObject()
    {
        return BaseObject;
    }

    public static LocationController Instance = LocationController.Create();

    public static RoomObject? GetRoom()
    {
        if (!NicknameId.IsNull(Instance.CurrentRoom))
        {
            return Instance.FindRoom(Instance.CurrentRoom)!.Control;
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

    internal static LocationController? s_created;
    internal static bool s_isCreated;

    internal static LocationController Create()
    {
        if (!s_isCreated)
        {
            s_created = new LocationController();
            s_isCreated = true;
        }
        return s_created!;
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

    internal static uint FindBaseObject(uint baseId)
    {
        if (ClientMain.Server != null)
        {
            Universe.StarSystem? system = Universe.GetSystem(Player.GetSystem());
            Universe.StarSystem.SystemObject @object = new();
            uint objectCount = system!.GetObjectCount();
            for (uint objectIndex = 0; objectIndex < objectCount; objectIndex++)
            {
                if (system.GetObject((int)objectIndex, @object) && @object.BaseId == baseId)
                {
                    return NicknameId.Create(@object.Nickname);
                }
            }
        }
        return 0;
    }
}
