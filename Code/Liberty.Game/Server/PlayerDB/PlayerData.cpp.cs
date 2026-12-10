
namespace Liberty.Game.Server;
using static Liberty.Game.Server.PlayerData_cpp;

public partial class CharacterData
{
    public CharacterData()
    {
        descripStrID = 0;
        shipArchetype = 0;
        money = 0;
        numKills = 0;
        numMissionSuccesses = 0;
        numMissionFailures = 0;
        hullStatus = 1.0f;
        baseHullStatus = 1.0f;
        @base = 0;
        lastBase = 0;
        room = 0;
        system = 0;
        rank = 0;
        affiliation = unchecked((uint)(-1));
        interfaceState = 0;
        fileName = "";
        timeStamp.dwLowDateTime = 0;
        timeStamp.dwHighDateTime = 0;
        position = default;
        orientation = Matrix3.Identity;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();
}

public partial class PlayerData
{
    public PlayerData()
    {
        shipArchetype = 0;
        relativeHealth = 0.0f;
        rank = 0;
        moneyNeededToNextRank = 0;
        reputation = -1;
        money = 0;
        worth = 0;
        shipArchetypeWhenLanding = 0;
        numKills = 0;
        numMissionSuccesses = 0;
        numMissionFailures = 0;
        skipAutosave = false;
        saveCount = 0;
        client = 0;
        cheatLatch = false;
        interfaceState = 0;
        damageScale = 1.0f;
        tradeOffer = null;
        tradePartner = 0;
        system = 0;
        ship = 0;
        createdShip = 0;
        @base = 0;
        unknown3F0 = 0;
        enteredBase = 0;
        location = 0;
        unknown3FC = 0;
        account = null;
        group = null;
        missionID = 0;
        missionSetBy = 0;
        unknown410 = 0;
        accountName = "";
        position = default;
        orientation = Matrix3.Identity;
    }

    public bool has_character()
    {
        if (IsMPServer())
        {
            return charFile.is_valid();
        }
        return true;
    }

    public void clear()
    {
        stop_trade_request(true);
        foreach (uint requester in tradeRequests)
        {
            PlayerData other = Players[requester];
            if (other.tradePartner != 0)
            {
                pClient.PlayerStopTradeRequest(other.tradePartner, Players[other.client].ship);
                other.tradePartner = 0;
            }
        }
        tradeRequests.clear();

        if (reputation != -1)
        {
            Reputation.Vibe.Free(reputation);
            reputation = -1;
        }

        accountName = "";
        characters.clear();
        shipArchetype = 0;
        relativeHealth = 0.0f;
        equipDescList.equip.clear();
        collisionGroups.clear();
        commCostume = new Costume();
        voice = "";
        baseCostume = new Costume();
        position = default;
        orientation = Matrix3.Identity;
        money = 666;
        numKills = 0;
        numMissionSuccesses = 0;
        numMissionFailures = 0;
        skipAutosave = false;
        saveCount = 0;
        if (account != null)
        {
            StdVector<uint> clients = account.clients;
            clients.erase(Std.remove(clients.begin(), clients.end(), client), clients.end());
        }
        client = 0;
        cheatLatch = false;

        equipIdMaker.Reset();
        system = 0;
        ship = 0;
        createdShip = 0;
        @base = 0;
        enteredBase = 0;
        unknown3F0 = 0;
        location = 0;
        unknown3FC = 0;
        unknown410 = 0;
        unknown414 = new ID_String("NO WHERE");
        charFile.invalidate();
        group = null;
        missionSetBy = 0;
        visits.clear();
    }

    public byte load(string? account_path, SLoginInfo info, uint client_id)
    {
        string accountID = PlayerDB_cpp.AsWide(info.account);

        account = Players.FindAccountFromName(ref accountID);
        if (account != null)
        {
            if (account.locked)
            {
                return LOGIN_LOCKED;
            }
            if (!account.enabled)
            {
                return LOGIN_BANNED;
            }
        }

        client = client_id;
        if (account != null)
        {
            account.clients.push_back(client_id);
        }

        accountName = Text.Fit(accountID, 40 - 1);

        byte result = LOGIN_NO_FOLDER;
        if (CRuntime._access(account_path, 6) == 0)
        {
            string restartFile = SaveFileName(RESTART_NAME);
            bool restart = false;
            foreach (string file in ListFolder(account_path, "*", FILE_EXTENSION, LIST_ALL))
            {
                if (load_character(account_path, file))
                {
                    result = LOGIN_OK;
                    if (!restart && CRuntime.StrICmp(file, restartFile) == 0)
                    {
                        restart = true;
                    }
                }
            }

            if (SinglePlayer())
            {
                if (!restart && Players.create_restart_file(account_path) && load_character(account_path, restartFile))
                {
                    result = LOGIN_OK;
                }
            }
            else
            {
                result = LOGIN_OK;
                SERVER_LOG("Login on account %S (\"%s\")\n", accountID, account_path);

                if (account != null)
                {
                    account.id = account_path;
                }
            }
        }

        system = 0;
        ship = 0;
        createdShip = 0;
        @base = 0;
        enteredBase = 0;
        unknown3F0 = 0;
        location = 0;
        unknown3FC = 0;
        account = Players.FindAccountFromName(ref accountID);
        unknown410 = 0;
        return result;
    }

    public bool load_character(string? dir, string? file)
    {
        CHARACTER_ID id = new();
        CopyCharFilename(ref id, file);
        CharacterData data = characters[id];

        string path = "";
        MakePath(ref path, dir, file, null);
        if (read_character(path, data))
        {
            data.fileName = Text.Fit(file, 512 - 1);
            return true;
        }

        SERVER_WARNING("Server/PlayerDB/PlayerData.cpp", 276, "Failed to load saved game %s", path);
        characters.erase(id);
        return false;
    }

    public void reload_character(string? file)
    {
        string name = "";
        MakePath(ref name, null, file, IsMPServer() ? null : FILE_EXTENSION);

        string path = "";
        GetAccountPath(ref path, accountName);
        MakePath(ref path, path, name, null);

        CHARACTER_ID id = new();
        CopyCharFilename(ref id, name);
        CharacterData data = characters[id];
        if (read_character(path, data))
        {
            data.fileName = Text.Fit(name, 512 - 1);
            return;
        }
        characters.erase(id);
    }

    public void get_character_list(FLPACKET_CHARACTERINFO info)
    {
        if (IsMPServer() && has_character())
        {
            save();
            Players.cleanup(client);
        }

        foreach (var entry in characters)
        {
            CharacterData data = entry.second;
            CCharacterSet.CharacterInfo character = new CCharacterSet.CharacterInfo();

            character.id = entry.first;
            character.unknown200 = IsSaveFile(data.fileName, RESTART_NAME);
            character.unknown201 = IsSaveFile(data.fileName, AUTOSAVE_NAME);
            character.inUse = played_by_other_client(entry.first);
            character.name = data.name;
            character.description = data.description;
            character.unknown224 = data.descripStrID;
            character.unknown228 = data.timeStamp.dwLowDateTime;
            character.unknown22C = data.timeStamp.dwHighDateTime;
            if (character.unknown201)
            {
                character.description = "";
                character.unknown224 = AUTOSAVE_STRID;
            }
            character.unknown230 = data.shipArchetype;
            character.unknown234 = (uint)data.money;
            character.unknown238 = (uint)data.numKills;
            character.unknown23C = (uint)data.numMissionSuccesses;
            character.unknown240 = (uint)data.numMissionFailures;
            character.unknown244 = data.hullStatus;
            character.equipment.CopyFrom(data.equipment);
            character.collisionGroups.CopyFrom(data.collisionGroups);
            character.unknown260 = data.system;
            character.unknown264 = data.@base;
            character.unknown268 = data.room;
            character.unknown26C = CreateID(data.voice);
            character.unknown270 = (uint)data.rank;
            character.costume = data.commCostume;
            character.commCostume = data.baseCostume;

            MetaNode<CCharacterSet.CharacterInfo>? prev = null;
            MetaNode<CCharacterSet.CharacterInfo>? node = null;
            while (info.characters.traverse(ref node))
            {
                if (CompareCharacters(character, node.data))
                {
                    break;
                }
                prev = node;
            }
            if (node != null)
            {
                info.characters.insert_after(prev, character);
            }
            else
            {
                info.characters.append(character);
            }
        }

        info.unknown14 = saveCount;
        saveCount = 0;
    }

    public bool played_by_other_client(in CHARACTER_ID id)
    {
        if (account == null)
        {
            return false;
        }
        foreach (uint other in account.clients)
        {
            if (other != client && Players[other].charFile == id)
            {
                return true;
            }
        }
        return false;
    }

    public bool destroy_character(in CHARACTER_ID id, uint client_id)
    {
        if (played_by_other_client(id))
        {
            return false;
        }

        if (charFile == id)
        {
            deselect_character(client_id);
        }

        var it = characters.find(id);
        if (it == characters.end())
        {
            return false;
        }

        string file = it.Value.second.fileName;
        if (IsSaveFile(file, RESTART_NAME))
        {
            return false;
        }

        string path = "";
        GetAccountPath(ref path, accountName);
        MakePath(ref path, path, file, null);
        file = CRuntime._strlwr(file);
        it.Value.second.fileName = file;

        string fileName = file;
        Players.DeleteCharacterFromID(ref fileName);
        CRuntime._unlink(path);
        characters.erase(it);

        if (!SinglePlayer())
        {
            SERVER_LOG("Delete character on account %S (\"%s\")\n", accountName, path);
        }
        return true;
    }

    public void deselect_character(uint client_id)
    {
        if (SinglePlayer() || !charFile.is_valid())
        {
            return;
        }

        PlayerData player = Players[client_id];
        Players.cleanup(client_id);
        SendControllerMessage((int)CONTROLLER_MSG_LOGOUT, client_id);
        if (player.group != null)
        {
            player.group.HandleClientLogout(client_id);
        }
        for (uint i = 1; i <= Players.maxPlayers; i++)
        {
            if (Players.is_valid(i) && i != client_id)
            {
                pClient.PlayerIsLeavingServer(i, client_id);
            }
        }
        SendControllerMessage((int)CONTROLLER_MSG_LOGIN, client_id);
        charFile.invalidate();
    }

    public bool select_character(in CHARACTER_ID id, uint client_id)
    {
        PlayerData player = Players[client_id];
        var it = characters.find(id);
        if (it == characters.end() || played_by_other_client(id))
        {
            return false;
        }
        CharacterData data = it.Value.second;

        if (!SinglePlayer())
        {
            uint groupID = Players.GetGroupID(client_id);

            if (charFile.is_valid())
            {
                Players.cleanup(client_id);
                if (id != charFile)
                {
                    SendControllerMessage((int)CONTROLLER_MSG_LOGOUT, client_id);
                    if (player.group != null)
                    {
                        player.group.HandleClientLogout(client_id);
                        groupID = 0;
                    }
                    for (uint i = 1; i <= Players.maxPlayers; i++)
                    {
                        if (Players.is_valid(i) && i != client_id)
                        {
                            pClient.PlayerIsLeavingServer(i, client_id);
                        }
                    }
                    SendControllerMessage((int)CONTROLLER_MSG_LOGIN, client_id);
                }
            }

            charFile = id;
            pClient.Send_FLPACKET_SERVER_PLAYERLIST_2(client_id);

            string name = data.name;
            uint maxPlayers = Players.maxPlayers;
            for (uint i = 1; i <= maxPlayers; i++)
            {
                if (!Players.is_valid(i))
                {
                    continue;
                }
                PlayerData other = Players[i];
                if (!other.has_character())
                {
                    continue;
                }

                uint otherRank = 0;
                Reputation.Vibe.GetRank(other.get_reputation(), ref otherRank);
                uint otherGroupID = Players.GetGroupID(i);
                if (i != client_id)
                {
                    pClient.Send_FLPACKET_SERVER_PLAYERLIST(client_id, other.get_character_name(), i, 1);
                    pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_4(client_id, i, otherGroupID);
                    pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_3(client_id, i, otherRank);
                    pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_5(client_id, i, other.system);
                }
                pClient.Send_FLPACKET_SERVER_PLAYERLIST(i, name, client_id, 0);
                pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_4(i, client_id, groupID);
                pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_3(i, client_id, (uint)data.rank);
                pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_5(i, client_id, data.system);
            }
        }

        string path = "";
        GetAccountPath(ref path, accountName);
        MakePath(ref path, path, data.fileName, null);
        SaveGameReader file = new SaveGameReader();
        file.open(path);
        using INI_Reader ini = new INI_Reader();
        ini.open_memory(CRuntime.Ansi(file.text()), file.size());
        if (SinglePlayer())
        {
            LoadGameTime(ini);
        }

        @base = data.@base;
        unknown3F0 = data.lastBase;
        location = data.room;
        if ((@base & ID_MASK) != 0)
        {
            unknown3F0 = @base;
            Universe.IBase? baseInfo = Universe.get_base(@base);
            system = baseInfo != null ? baseInfo.get_system() : data.system;
        }
        else
        {
            system = data.system;
        }

        if (reputation != -1)
        {
            Reputation.Vibe.Free(reputation);
            reputation = -1;
        }
        AllocReputationID(ref reputation);
        Reputation.Vibe.Alloc(reputation);
        Reputation.Vibe.SetClientID(reputation, client_id);
        FmtStr empty = new FmtStr();
        Reputation.Vibe.Set(reputation, data.affiliation, (uint)data.rank, (byte)data.relations.size(),
            data.relations.data(), empty, empty, data.name);

        commCostume = data.commCostume;
        voice = data.voice;
        baseCostume = data.baseCostume;
        position = data.position;
        orientation = data.orientation;
        shipArchetype = data.shipArchetype;
        relativeHealth = data.hullStatus;
        equipDescList.equip.CopyFromDeep(data.equipment.equip);
        collisionGroups.CopyFrom(data.collisionGroups);
        money = data.money;
        equipIdMaker.CopyFrom(data.equipIdMaker);
        numKills = data.numKills;
        numMissionSuccesses = data.numMissionSuccesses;
        numMissionFailures = data.numMissionFailures;
        saveCount = 0;
        location = 0;
        unknown3FC = 0;
        ship = 0;
        createdShip = 0;
        unknown410 = 0;
        skipAutosave = false;
        unknown414 = data.startingRing;
        rank = data.rank;
        weaponGroups = data.weaponGroups;
        visits.CopyFrom(data.visits);
        CopyFmtStrList(missionLog, data.missionLog);
        interfaceState = data.interfaceState;

        send_visits(client_id);
        pClient.Send_FLPACKET_COMMON_SET_WEAPON_GROUP(client_id, weaponGroups);
        send_mission_log(client_id);
        pClient.Send_FLPACKET_COMMON_SET_INTERFACE_STATE(client_id, interfaceState);

        ContentLoadData message = new ContentLoadData();
        message.client = client_id;
        message.ini = ini;
        SendControllerMessage((int)CONTROLLER_MSG_CHARACTER_LOADED, message);
        return true;
    }

    public bool create_character(in SCreateCharacterInfo info)
    {
        string name = NewCharacterName(info);
        string path = "";
        string encoded = "";
        GetAccountPath(ref path, accountName);
        EncodeName(ref encoded, name);
        string fileName = encoded + "." + FILE_EXTENSION;
        MakePath(ref path, path, encoded, FILE_EXTENSION);

        NewChar.Faction? faction = NewChar.TheDB.find_faction(info.nickName);
        NewChar.Package? package = NewChar.TheDB.find_package(info.package);
        NewChar.Base? @base = NewChar.TheDB.find_base(info.@base);
        NewChar.Pilot? pilot = NewChar.TheDB.find_pilot(info.pilot);
        if (faction == null && package == null && @base == null && pilot == null)
        {
            return false;
        }

        bool created = false;
        SaveGameWriter writer = new SaveGameWriter();
        if (writer.open(path))
        {
            string exe = Text.Fit(global::System.Environment.ProcessPath, CRuntime.MAX_PATH - 1);
            CRuntime._splitpath(exe, out string drive, out string dir, out _, out _);
            exe = Text.Fit(CRuntime._makepath(drive, dir, SinglePlayer() ? "NewCharacter.fl" : "MPNewCharacter.fl", null), CRuntime.MAX_PATH - 1);

            SaveGameReader templ = new SaveGameReader();
            using INI_Reader ini = new INI_Reader();
            if (templ.open(exe))
            {
                ini.open_memory(CRuntime.Ansi(templ.text()), templ.size());
                if (faction != null && package != null && @base != null && pilot != null)
                {
                    while (ini.read_header())
                    {
                        writer.write_header(ini.get_header_ptr());
                        while (ini.read_value())
                        {
                            string? key = ini.get_name_ptr();
                            if (CRuntime.StrICmp(key, "%%Package%%") == 0)
                            {
                                writer.write_string("ship_archetype", package.ship);
                                Loadout.Map? loadout = Loadout.Get(Loadout.GetID(package.loadout));
                                if (loadout == null)
                                {
                                    continue;
                                }
                                foreach (EquipDesc item in loadout.equipment.equip)
                                {
                                    Archetype.Equipment? equipment = Archetype.GetEquipment(item.get_arch_id());
                                    if (equipment == null)
                                    {
                                        continue;
                                    }
                                    string line;
                                    if (item.is_equipped())
                                    {
                                        line = Text.Fit(CFormat.Sprintf("%u, %s", equipment.get_id(),
                                            (string)item.get_hardpoint()), 256 - 1);
                                        writer.write_string("equip", line);
                                    }
                                    else
                                    {
                                        line = Text.Fit(CFormat.Sprintf("%u, %d", equipment.get_id(), item.get_count()), 256 - 1);
                                        writer.write_string("cargo", line);
                                    }
                                }
                                continue;
                            }

                            string line2 = "";
                            uint count = ini.get_num_parameters();
                            for (uint i = 0; i < count; i++)
                            {
                                if (i != 0)
                                {
                                    line2 += ", ";
                                }

                                string? value = ini.get_value_string(i);
                                string replaced = "";
                                if (CRuntime.CharAt(value, 0) == '%')
                                {
                                    if (CRuntime.StrICmp(value, "%%Name%%") == 0)
                                    {
                                        replaced = TextToHex(name);
                                        value = replaced;
                                    }
                                    else if (CRuntime.StrICmp(value, "%%Faction%%") == 0)
                                    {
                                        value = faction.nickname;
                                    }
                                    else if (CRuntime.StrICmp(value, "%%Money%%") == 0)
                                    {
                                        replaced = CFormat.Sprintf("%d", package.money);
                                        value = replaced;
                                    }
                                    else if (CRuntime.StrICmp(value, "%%Base_Costume%%") == 0)
                                    {
                                        value = pilot.baseCostume;
                                    }
                                    else if (CRuntime.StrICmp(value, "%%Comm_Costume%%") == 0)
                                    {
                                        value = pilot.commCostume;
                                    }
                                    else if (CRuntime.StrICmp(value, "%%Voice%%") == 0)
                                    {
                                        value = pilot.voice;
                                    }
                                    else if (CRuntime.StrICmp(value, "%%Home_System%%") == 0)
                                    {
                                        Universe.IBase? home = Universe.get_base(@base.id);
                                        if (home != null)
                                        {
                                            Universe.ISystem? homeSystem = Universe.get_system(home.get_system());
                                            if (homeSystem != null)
                                            {
                                                value = homeSystem.get_nickname();
                                            }
                                        }
                                    }
                                    else if (CRuntime.StrICmp(value, "%%Home_Base%%") == 0)
                                    {
                                        value = @base.nickname;
                                    }
                                }
                                line2 += value;
                            }
                            writer.write_string(key, line2);
                        }
                        writer.write_line(null);
                    }
                    created = true;
                }
                ini.close();
            }
            writer.close();
        }

        if (created)
        {
            reload_character(fileName);
            if (!SinglePlayer())
            {
                SERVER_LOG("Create character on account %S (\"%s\")\n", accountName, path);
            }
        }
        writer.Delete();
        return created;
    }

    public void reload_ship_data()
    {
        if (!IsMPServer())
        {
            SERVER_ERROR("Server/PlayerDB/PlayerData.cpp", 780, "reload_ship_data() is not valid in singleplayer\n");
        }

        @base = unknown3F0;
        CharacterData data = characters[charFile];
        relativeHealth = data.baseHullStatus;
        collisionGroups.CopyFrom(data.baseCollisionGroups);

        EquipDescList equipment = new EquipDescList();
        foreach (EquipDesc item in data.baseEquipment.equip)
        {
            if (item.is_equipped())
            {
                equipment.equip.push_back(item.Clone());
            }
        }
        foreach (EquipDesc item in equipDescList.equip)
        {
            if (item.is_equipped())
            {
                continue;
            }
            Archetype.Equipment? archetype = Archetype.GetEquipment(item.get_arch_id());
            if (archetype == null)
            {
                continue;
            }
            Archetype.AClassType type = archetype.get_class_type();
            if (type == Archetype.AClassType.SHIELD_BATTERY || type == Archetype.AClassType.REPAIR_KIT || type == Archetype.AClassType.MUNITION ||
                type == Archetype.AClassType.MINE || type == Archetype.AClassType.COUNTER_MEASURE)
            {
                equipment.equip.push_back(item.Clone());
            }
        }

        equipDescList.equip.CopyFromDeep(equipment.equip);
        data.baseEquipment.equip.CopyFromDeep(equipDescList.equip);
        data.equipment.equip.CopyFromDeep(equipDescList.equip);
    }

    public void set_difficulty_scale(float scale)
    {
        damageScale = scale > 0.0f ? scale : 0.0f;
        damageScale = damageScale < 2.0f ? damageScale : 2.0f;
    }

    public uint get_ship_archetype()
    {
        return shipArchetype;
    }

    public void set_ship_archetype(uint arch_id)
    {
        if (arch_id != 0 && Archetype.GetShip(arch_id) == null)
        {
            return;
        }

        if (shipArchetype != arch_id)
        {
            collisionGroups.clear();
            if ((arch_id & ID_MASK) != 0)
            {
                Archetype.Ship? archetype = Archetype.GetShip(arch_id);
                if (archetype != null)
                {
                    archetype.get_undamaged_collision_group_list(collisionGroups);
                }
                else
                {
                    SERVER_ERROR("Server/PlayerDB/PlayerData.cpp", 858, "Error retrieving ship type %u", arch_id);
                }
            }
        }

        shipArchetype = arch_id;
        pClient.Send_FLPACKET_SERVER_SETSHIPARCH(client, arch_id);
        SendControllerMessage((int)CONTROLLER_MSG_SHIP_CHANGED, client);
    }

    public float get_relative_health()
    {
        return relativeHealth;
    }

    public void set_hull_status(float status, bool notify)
    {
        relativeHealth = status;
        if (notify)
        {
            pClient.Send_FLPACKET_SERVER_SETHULLSTATUS(client, status);
        }
    }

    public ref readonly Vector get_position()
    {
        return ref position;
    }

    public ref readonly Matrix3 get_orientation()
    {
        return ref orientation;
    }

    public EquipDescList get_equip_desc_list()
    {
        return equipDescList;
    }

    public void set_equipment(EquipDescList list)
    {
        if (!has_character())
        {
            return;
        }

        equipDescList.CopyFrom(list);
        foreach (EquipDesc item in equipDescList.equip)
        {
            if (item.get_id() == SUBOBJ_ID_NONE)
            {
                item.set_id(equipIdMaker.CreateEquipID());
            }
        }

        EquipDescVector equipment = new EquipDescVector(equipDescList);
        pClient.Send_FLPACKET_SERVER_SETEQUIPMENT(client, equipment);
        SendControllerMessage((int)CONTROLLER_MSG_PLAYER_CHANGED, client);
    }

    public StdList<CollisionGroupDesc> get_collision_groups()
    {
        return collisionGroups;
    }

    public void set_collision_groups(StdList<CollisionGroupDesc> groups)
    {
        collisionGroups.CopyFrom(groups);
        pClient.Send_FLPACKET_SERVER_SETCOLLISIONGROUPS(client, collisionGroups);
    }

    public void set_group_health(ushort id, float health)
    {
        foreach (ref CollisionGroupDesc group in collisionGroups)
        {
            if (group.id == id)
            {
                group.health = health;
                return;
            }
        }
    }

    public ushort add_item(uint arch_id, in CacheString hardpoint, int count, float status, bool equipped, bool mission, bool notify)
    {
        if (!has_character())
        {
            return SUBOBJ_ID_NONE;
        }

        bool combine = arch_is_combinable(arch_id) && !mission;
        EquipDesc? stack = combine ? equipDescList.find_matching_cargo(arch_id, 0, 1.0f) : null;
        ushort id = stack != null ? stack.get_id() : equipIdMaker.CreateEquipID();

        EquipDesc item = new EquipDesc();
        item.set_arch_id(arch_id);
        item.set_id(id);
        item.set_hardpoint(hardpoint);
        item.set_count(count);
        item.set_status(status);
        item.set_equipped(equipped);
        item.set_temporary(mission);
        int result = equipDescList.add_equipment_item(item, combine);

        if (notify)
        {
            pClient.Send_FLPACKET_SERVER_SETADDITEM(client, (uint)result, item);
        }
        SendControllerMessage((int)CONTROLLER_MSG_PLAYER_CHANGED, client);
        return id;
    }

    public void modify_item(ushort id, in CacheString hardpoint, int count, float status, bool equipped, bool arg5)
    {
        if (!has_character())
        {
            return;
        }

        EquipDesc? item = equipDescList.find_equipment_item(id);
        if (item == null)
        {
            SERVER_ERROR("Server/PlayerDB/PlayerData.cpp", 986, "PlayerData::modify_item(): CLI(%d) ID(0x%X) NEW_STATUS(%f). " +
                "Couldn't find item, expect strange inventory behavior", client, id, status);
            return;
        }

        item.set_hardpoint(hardpoint);
        item.set_count(count);
        item.set_status(status);
        item.set_equipped(equipped);
        SendControllerMessage((int)CONTROLLER_MSG_PLAYER_CHANGED, client);
    }

    public void remove_item(ushort id, int count, bool notify)
    {
        if (!has_character())
        {
            return;
        }

        int result = equipDescList.remove_equipment_item(id, count);
        if (notify)
        {
            pClient.Send_FLPACKET_SERVER_SETREMOVEITEM(client, (uint)result, id, (uint)count);
        }
        SendControllerMessage((int)CONTROLLER_MSG_PLAYER_CHANGED, client);
    }

    public ushort add_cargo(uint arch_id, int count, float status, bool mission, bool notify)
    {
        return add_item(arch_id, EquipDesc.CARGO_BAY_HP_NAME, count, status, false, mission, notify);
    }

    public void remove_cargo(uint good, int count, float health, bool notify)
    {
        EquipDesc? cargo = equipDescList.find_matching_cargo(good, count, health);
        if (cargo != null)
        {
            remove_item(cargo.get_id(), count, notify);
        }
        else
        {
            SERVER_WARNING("Server/PlayerDB/PlayerData.cpp", 1026, "Tried to remove cargo player doesn't have!");
        }
    }

    public void prepare_launch()
    {
    }

    public int get_money()
    {
        if (money < 0)
        {
            return 0;
        }
        return money > MAX_MONEY ? MAX_MONEY : money;
    }

    public void set_money(int amount)
    {
        if (!has_character())
        {
            return;
        }

        if (amount < 0)
        {
            amount = 0;
        }
        else if (amount > MAX_MONEY)
        {
            amount = MAX_MONEY;
        }
        money = amount;
        pClient.Send_FLPACKET_SERVER_SETCASH(client, (uint)amount);
        SendControllerMessage((int)CONTROLLER_MSG_PLAYER_CHANGED, client);
    }

    public void adjust_cash(int amount, bool earned)
    {
        if (earned)
        {
            worth += amount;
        }

        int cash = money + amount;
        if (!has_character())
        {
            return;
        }

        if (cash < 0)
        {
            cash = 0;
        }
        else if (cash > MAX_MONEY)
        {
            cash = MAX_MONEY;
        }
        money = cash;
        pClient.Send_FLPACKET_SERVER_SETCASH(client, (uint)cash);
        SendControllerMessage((int)CONTROLLER_MSG_PLAYER_CHANGED, client);
    }

    public int get_rank()
    {
        return rank;
    }

    private static string get_character_name_BAD_NAME = ">>>BAD   NAME<<<";

    public string? get_character_name()
    {
        FmtStr first = new FmtStr();
        FmtStr second = new FmtStr();
        string? name = get_character_name_BAD_NAME;
        if (Reputation.Vibe.GetName(reputation, first, second, ref name) == -2)
        {
            name = get_character_name_BAD_NAME;
        }
        return name;
    }

    public void add_visit(uint id, byte flags)
    {
        newVisits.push_back(new VisitEntry() { id = id, flags = flags });
    }

    public void set_visit(uint id, byte flags)
    {
        var it = visits.find(id);
        if (it != visits.end())
        {
            flags = (byte)(flags | (byte)it.Value.second);
        }
        visits[id] = (sbyte)flags;
    }

    public bool visit_allowed(uint id, byte flags)
    {
        var it = visits.find(id);
        if (it != visits.end())
        {
            flags = (byte)(flags | (byte)it.Value.second);
        }
        return !((flags & 0x10) != 0 && (flags & VISIT_FLUSHED) != 0);
    }

    public void flush_visits()
    {
        foreach (VisitEntry visit in newVisits)
        {
            set_visit(visit.id, (byte)(visit.flags | VISIT_FLUSHED));
        }
        newVisits.clear();
    }

    public void send_visits(uint to)
    {
        StdVector<VisitEntry> list = new StdVector<VisitEntry>();
        list.reserve(visits.size());
        foreach (var visit in visits)
        {
            list.push_back(new VisitEntry() { id = visit.first, flags = (byte)visit.second });
        }
        pClient.Send_FLPACKET_COMMON_SET_VISITED_STATE(to, list);
    }

    public void set_weapon_groups(string? groups)
    {
        weaponGroups = groups;
    }

    public void set_mission_log(MissionLogData log)
    {
        if (log.type == 0)
        {
            missionLog.clear();
        }
        else if (log.type == 1)
        {
            foreach (FmtStr text in log.entries)
            {
                missionLog.push_front(text.Clone());
            }
        }
    }

    public void send_mission_log(uint to)
    {
        MissionLogData log = new MissionLogData();
        log.type = 1;
        CopyFmtStrList(log.entries, missionLog);
        pClient.Send_FLPACKET_COMMON_SET_MISSION_LOG(to, log);
    }

    public void request_trade(uint other)
    {
        stop_trade_request(true);

        PlayerData partner = Players[other];
        if (partner.client != 0)
        {
            partner.tradeRequests.push_back(client);
            tradePartner = other;
            pClient.PlayerRequestTrade(other, ship);
        }
    }

    public void stop_trade_request(bool remove)
    {
        if (tradePartner == 0)
        {
            return;
        }

        pClient.PlayerStopTradeRequest(tradePartner, Players[client].ship);
        if (remove)
        {
            Players[tradePartner].tradeRequests.remove(client);
        }
        tradePartner = 0;
    }

    public void terminate_trade()
    {
        if (tradeOffer != null)
        {
            Globals.Server.TerminateTrade(client, 0);
        }
    }
}

internal static partial class PlayerData_cpp
{
    internal const byte VISIT_FLUSHED = 0x08;

    internal static bool CompareCharacters(CCharacterSet.CharacterInfo? a, CCharacterSet.CharacterInfo? b)
    {
        if (a.unknown200 != b.unknown200)
        {
            return a.unknown200;
        }
        if (a.unknown201 != b.unknown201)
        {
            return a.unknown201;
        }
        FILETIME timeA = new FILETIME(a.unknown228, a.unknown22C);
        FILETIME timeB = new FILETIME(b.unknown228, b.unknown22C);
        return CRuntime.CompareFileTime(timeA, timeB) == 1;
    }

    internal static string SaveFileName(string? name)
    {
        return name + "." + FILE_EXTENSION;
    }

    internal static bool IsSaveFile(string? file, string? name)
    {
        return CRuntime.StrICmp(SaveFileName(name), file) == 0;
    }

    internal static void CopyCharFilename(ref CHARACTER_ID id, string? source)
    {
        global::System.Span<byte> bytes = global::System.Runtime.InteropServices.MemoryMarshal.Cast<sbyte, byte>((global::System.Span<sbyte>)id.charFilename);
        bytes.Clear();
        new global::System.ReadOnlySpan<byte>(CRuntime.Ansi(Text.Fit(source ?? "", bytes.Length - 1))).CopyTo(bytes);
    }

    internal static void CopyFmtStrList(StdList<FmtStr> to, StdList<FmtStr> from)
    {
        if (!object.ReferenceEquals(to, from))
        {
            to.clear();
            foreach (FmtStr text in from)
            {
                to.push_back(text.Clone());
            }
        }
    }
}
