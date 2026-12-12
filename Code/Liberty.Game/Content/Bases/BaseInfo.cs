using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Bases;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Bases;

public class BaseInfo : ICommReferrable
{
    public void ReadVendor(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("num_offers"))
            {
                Offers.MinOffers = ini.GetValueInt(0);
                Offers.MaxOffers = ini.GetValueInt(1);
            }
        }
    }

    public RoomInfo RoomAt(uint location)
    {
        if (!Rooms.TryGetValue(location, out RoomInfo? room))
        {
            room = new RoomInfo();
            Rooms.Add(location, room);
        }
        return room;
    }

    public Character? PlaceCharacter(Character character, uint location)
    {
        Character placed = character.Clone();
        RoomAt(location).Characters.Insert(0, placed);
        return placed;
    }

    public uint Base;
    public int LoadCount;
    public uint LocalFaction;
    public WeightedVector<BaseFaction> Factions = new();
    public OfferCount Offers = new();
    public SortedDictionary<uint, RoomInfo> Rooms = new();
    public Dictionary<uint, NpcRecord> Npcs = new();
    public List<Scene> RunningScenes = new();
    public List<MissionBaseRoom> MissionRooms = new();

    public CommReferrableState CommReferrableState { get; } = new();

    protected virtual void Destruct()
    {
        foreach (MissionBaseRoom missionRoom in MissionRooms)
        {
            missionRoom.Fixtures.Clear();
        }
        foreach (RoomInfo room in Rooms.Values)
        {
            foreach (Character character in room.Characters)
            {
                character.Delete();
            }
        }
    }

    public void Delete() => Destruct();

    public BaseInfo(uint @base)
    {
        this.Base = @base;
        LoadCount = 0;
        LocalFaction = unchecked((uint)-1);
    }

    public SystemInfo? GetSystem()
    {
        uint system = 0;
        if (GameApi.GetSystem(ref system, Base))
        {
            return SystemInfo.Get(system);
        }
        return null;
    }

    public void ReadMissionBase(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (ini.IsValue("local_faction"))
            {
                Reputations.GetReputationGroup(ref LocalFaction, ini.GetValueString());
            }
            else if (ini.IsValue("diff"))
            {
            }
            else
            {
                ((ICommReferrable)this).ReadCommIniData(ini);
            }
        }

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("BaseFaction"))
            {
                BaseFaction faction = new();
                float weight = DefaultFactionWeight;

                while (ini.ReadValue())
                {
                    if (ini.IsValue("faction"))
                    {
                        Reputations.GetReputationGroup(ref faction.Faction, ini.GetValueString());
                    }
                    else if (ini.IsValue("weight"))
                    {
                        weight = ini.GetValueFloat(0);
                    }
                    else if (ini.IsValue("mission_type"))
                    {
                        NpcMission mission = new();
                        mission.SetType("DestroyMission");
                        mission.MinDifficulty = ini.GetValueFloat(1);
                        mission.MaxDifficulty = ini.GetValueFloat(2);

                        float missionWeight = !ini.IsValueEmpty(3) ? ini.GetValueFloat(3) : DefaultMissionWeight;
                        faction.Missions.Add((mission, missionWeight));
                    }
                    else if (ini.IsValue("npc"))
                    {
                        faction.Npcs.AddUnique(NicknameId.Create(ini.GetValueString()));
                    }
                }

                Factions.Add((faction, weight));
            }
            else if (ini.IsHeader("mBase"))
            {
                break;
            }
        }
    }

    public void Load(IniFileReader? ini)
    {
        if (LoadCount++ != 0)
        {
            return;
        }

        IniFileReader reader = new();
        if (ini == null)
        {
            FindBaseSection(reader, Base);
            ini = reader;
        }

        while (ini.ReadHeader())
        {
            if (ini.IsHeader("MVendor"))
            {
                ReadVendor(ini);
            }
            else if (ini.IsHeader("GF_NPC"))
            {
                NpcRecord npc = new();
                IdString nickname = new();
                NpcRecord.ReadNpc(ref nickname, npc, ini, Base);
                Npcs.TryAdd(nickname.Id, npc);
            }
            else if (ini.IsHeader("mRoom"))
            {
                MissionBaseRoom missionRoom = new();
                while (ini.ReadValue())
                {
                    if (ini.IsValue("nickname"))
                    {
                        missionRoom.Room = Gameflow.FindLocation(Base, ini.GetValueString());
                    }
                    else if (ini.IsValue("character_density"))
                    {
                        missionRoom.CharacterDensity = ini.GetValueInt(0);
                    }
                    else if (ini.IsValue("fixture"))
                    {
                        Fixture fixture = new();
                        if (Npcs.TryGetValue(NicknameId.Create(ini.GetValueString(0)), out NpcRecord? record))
                        {
                            fixture.Npc = record;
                            if (Gameflow.GetCharacterPlacementByName(missionRoom.Room, ini.GetValueString(1), ref fixture.Placement))
                            {
                                fixture.Name = ini.GetValueString(2) ?? "";
                                fixture.Type = ini.GetValueString(3) ?? "";
                                missionRoom.Fixtures.Add(fixture);
                            }
                        }
                    }
                }

                if ((missionRoom.Room & 0x3FFFFFFF) != 0)
                {
                    MissionRooms.Add(missionRoom);
                }
                else
                {
                    missionRoom.Fixtures.Clear();
                }
            }
            else if (ini.IsHeader("mBase"))
            {
                break;
            }
        }

        foreach ((BaseFaction faction, float _) in Factions)
        {
            foreach (uint npc in faction.Npcs)
            {
                if (Npcs.TryGetValue(npc, out NpcRecord? record))
                {
                    record.Affiliation = faction.Faction;
                }
            }
        }
    }

    public void Unload()
    {
        if (--LoadCount == 0)
        {
            foreach (RoomInfo room in Rooms.Values)
            {
                foreach (Character character in room.Characters)
                {
                    character.Delete();
                }
            }
            Rooms.Clear();
            foreach (MissionBaseRoom missionRoom in MissionRooms)
            {
                missionRoom.Fixtures.Clear();
            }
            MissionRooms.Clear();
            Npcs.Clear();
        }
    }

    public void GetCommoditiesForSale(List<GoodCount> goods)
    {
        int count = 0;
        Markets.GetCommoditiesForSaleCount(Base, ref count);
        if (count == 0)
        {
            goods.Clear();
            return;
        }

        uint[] ids = new uint[count];
        Markets.GetCommoditiesForSale(Base, ids, ref count);
        for (int commodityIndex = 0; commodityIndex < count; commodityIndex++)
        {
            goods.Add(new GoodCount(ids[commodityIndex], 1));
        }
    }

    public void GetCommoditiesInDemand(List<GoodCount> goods)
    {
        int count = 0;
        Markets.GetCommoditiesInDemandCount(Base, ref count);
        if (count == 0)
        {
            goods.Clear();
            return;
        }

        uint[] ids = new uint[count];
        Markets.GetCommoditiesInDemand(Base, ids, ref count);
        for (int commodityIndex = 0; commodityIndex < count; commodityIndex++)
        {
            int minInventory = 0;
            Markets.GetMinInventory(Base, ids[commodityIndex], ref minInventory);
            goods.Add(new GoodCount(ids[commodityIndex], (uint)minInventory));
        }
    }

    public BaseFaction? FindFaction(uint faction)
    {
        foreach ((BaseFaction entry, float _) in Factions)
        {
            if (entry.Faction == faction)
            {
                return entry;
            }
        }
        return null;
    }

    public RoomInfo? FindRoom(uint location)
    {
        return Rooms.GetValueOrDefault(location);
    }

    public int GetRoomDensity(uint room)
    {
        foreach (MissionBaseRoom missionRoom in MissionRooms)
        {
            if (missionRoom.Room == room)
            {
                return missionRoom.CharacterDensity;
            }
        }
        return 0;
    }

    public uint FindDockObject(ref Vector position)
    {
        DockObjectFinder finder = new(Base, ref position);
        StarSystems.EnumerateObjects(GetSystem()!.GetId(), finder);
        position = finder.Position;
        return finder.DockObject;
    }

    public static void ClearAll()
    {
        SortedDictionary<uint, BaseInfo> baseInfos = ContentModule.Current._baseInfos;
        foreach (BaseInfo info in baseInfos.Values)
        {
            info.Delete();
        }
        baseInfos.Clear();
    }

    public static void LoadAll()
    {
        ClearAll();
        CreateAll();
    }

    public static BaseInfo? Find(uint @base)
    {
        return ContentModule.Current._baseInfos.GetValueOrDefault(@base);
    }
    internal const float DefaultFactionWeight = -1.0f;
    internal const float DefaultMissionWeight = 1.0f;

    internal static void FindBaseSection(IniFileReader ini, uint @base)
    {
        if (!ContentData.OpenIni("missions\\mBases.ini", ini))
        {
            return;
        }

        string nickname = "";
        GameApi.GetBaseNickname(ref nickname, 64u, @base);
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("MBase"))
            {
                continue;
            }

            while (ini.ReadValue())
            {
                if (ini.IsValue("nickname") && string.Equals(nickname, ini.GetValueString(), StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }
        }
    }

    internal static void CreateAll()
    {
        uint @base = 0;
        while (GameApi.NextBaseId(ref @base))
        {
            ContentModule.Current._baseInfos.TryAdd(@base, new BaseInfo(@base));
        }

        IniFileReader ini = new();
        if (ContentData.OpenIni("missions\\mBases.ini", ini))
        {
            ini.ReadHeader();
        }

        while (!ini.IsEnd() && ini.IsHeader("mBase"))
        {
            ini.ReadValue();
            if (GameApi.GetBaseId(ref @base, ini.GetValueString()))
            {
                if (ContentModule.Current._baseInfos.TryGetValue(@base, out BaseInfo? info))
                {
                    info.ReadMissionBase(ini);
                    continue;
                }
            }
            while (ini.ReadHeader() && !ini.IsHeader("mBase"))
            {
            }
        }
    }

    public Character? AddCharacter(CharacterInfo info)
    {
        Character character = new();
        character.Create(info);
        Character? result = PlaceCharacter(character, info.Location);
        character.Delete();
        return result;
    }

    public void ReleaseCharacter(Character? character, List<SceneActor>? keptActors)
    {
        if (--character.References != 0)
        {
            return;
        }

        if (keptActors != null)
        {
            foreach (SceneActor actor in keptActors)
            {
                if (actor.Fixture == character.Fixture)
                {
                    return;
                }
            }
        }

        RoomInfo room = Rooms[character.Location];
        if (character.Offer.Type != Offer.None)
        {
            character.SetBehavior(Character.NoBehavior);
        }

        uint handle = character.Handle;
        Gameflow.CharacterDestroy(ref handle);
        character.Delete();
        room.Characters.Remove(character);
    }

    public bool FindCharacter(ref Character? character, uint handle)
    {
        foreach (RoomInfo room in Rooms.Values)
        {
            List<Character> characters = room.Characters;
            foreach (Character candidate in characters)
            {
                if (candidate.Handle == handle)
                {
                    character = candidate;
                    return true;
                }
            }
        }
        return false;
    }

    public void AddClient(uint client)
    {
        foreach (MissionBaseRoom missionRoom in MissionRooms)
        {
            foreach (Fixture fixture in missionRoom.Fixtures)
            {
                RoomInfo? room = FindRoom(missionRoom.Room);
                if (room != null)
                {
                    if (room.HasUser(client, (uint)fixture.Placement))
                    {
                        continue;
                    }

                    Character? character = default;
                    if (room.FindCharacter(fixture.Type, client, ref character))
                    {
                        character.References++;
                        room.ClientCharacters.Add(character);
                        continue;
                    }
                }

                CharacterInfo info = new();
                info.IndividualName = fixture.Npc!.IndividualName;
                info.Affiliation = fixture.Npc.Affiliation;
                info.Client = client;
                info.Location = missionRoom.Room;
                info.Placement = fixture.Placement;
                info.Fixture = fixture.Type;
                info.Posture = fixture.Name;
                info.Costume = fixture.Npc.Costume;
                info.Nickname = fixture.Npc.Nickname;
                info.Voice = fixture.Npc.Voice;

                Character? clientCharacter = AddCharacter(info);
                FindRoom(missionRoom.Room)!.ClientCharacters.Add(clientCharacter);

                Offer offer = new();
                fixture.Npc.MakeOffer(offer, ContentPlayer.Find(client));
                clientCharacter.SetOffer(offer);
                CharacterScripts.StartCharacterScript(clientCharacter);
                offer.Delete();
            }
        }
    }

    public void RemoveClient(uint client)
    {
        foreach (RoomInfo room in Rooms.Values)
        {
            List<Character> characters = room.ClientCharacters;
            for (int index = 0; index < characters.Count;)
            {
                Character character = characters[index];
                if (character.Client == client)
                {
                    ReleaseCharacter(character, null);
                    characters.RemoveAt(index);
                }
                else
                {
                    ++index;
                }
            }
        }
    }

    public int StartScene(SceneInfo info, uint client, uint user)
    {
        int id = ContentModule.Current._nextSceneId++;

        Scene scene = new();
        scene.Base = this;
        scene.Id = id;
        scene.Client = client;
        scene.Location = info.Location;

        CharacterBehaviorDescription behavior = new();
        behavior.Location = info.Location;
        behavior.Rtc = info.Rtc;
        behavior.Autoplay = info.Autoplay;
        behavior.Skippable = false;
        behavior.BindCharacter = false;
        behavior.PlaceEntities = true;
        foreach (SceneLine line in Scene.s_sceneLines)
        {
            CharacterScripts.AddScriptString(behavior, info.GetString(line.Id), line.Type);
        }
        behavior.CharacterCount = 0;
        behavior.RelocateLocation = (int)info.RelocateLocation;
        behavior.StartRoom = info.StartRoom;
        behavior.OfferText.BeginMadLib(info.Text);
        behavior.OfferType = info.GetString(3) != null ? 3 : 5;
        behavior.User = user;
        behavior.Client = client;
        behavior.ResponseType = 0;

        RoomInfo room = RoomAt(info.Location);
        scene.Users.EnsureCapacity(info.ReservedPlacements.Count);
        foreach (int spot in info.ReservedPlacements)
        {
            room.AddUser(client, (uint)spot);
            scene.Users.Add(spot);
        }

        for (int actorIndex = info.Actors.Count - 1; actorIndex >= 0; actorIndex--)
        {
            SceneActor actor = info.Actors[actorIndex];
            Character? character = default;

            bool standingAtFixture = actor.Fixture.Length != 0 && room.FindCharacter(actor.Fixture, client, ref character);
            if (!standingAtFixture)
            {
                CharacterInfo characterInfo = new();
                characterInfo.Client = client;
                characterInfo.IndividualName = actor.Npc!.IndividualName;
                characterInfo.Affiliation = actor.Npc.Affiliation;
                characterInfo.Costume = actor.Npc.Costume;
                characterInfo.Voice = actor.Npc.Voice;
                characterInfo.Location = info.Location;
                characterInfo.Placement = actor.Placement;
                characterInfo.Fixture = actor.Fixture;
                characterInfo.Posture = actor.Posture;

                Character newCharacter = new();
                newCharacter.Create(characterInfo);
                behavior.Fixtures[actorIndex] = actor.Fixture;
                behavior.Characters[actorIndex] = newCharacter.Handle;
                character = PlaceCharacter(newCharacter, info.Location);
                newCharacter.Delete();
            }
            else
            {
                character.References++;
                behavior.Fixtures[actorIndex] = character.Fixture;
                behavior.Characters[actorIndex] = character.Handle;
            }

            behavior.CharacterCount++;
            if (actorIndex == 0)
            {
                uint behaviorId = Gameflow.CharacterBehaviorCreate(behavior);
                character.SetOffer(new Offer());
                character.SetBehavior(behaviorId);
            }
            else if (character.Offer.Type == Offer.None)
            {
                character.SetBehavior(Character.NoBehavior);
            }

            scene.Characters.Insert(0, character);
        }

        RunningScenes.Add(scene);
        return id;
    }

    public void EndScene(int id, List<SceneActor>? keptActors)
    {
        foreach (Scene scene in RunningScenes)
        {
            if (scene.Id == id)
            {
                scene.End(keptActors);
                RunningScenes.Remove(scene);
                break;
            }
        }
    }
}
