using System.Collections.Generic;

namespace Liberty.Game.Server;
using static Liberty.Game.Server.PlayerData_cpp;

public partial class CharacterData
{
    public CharacterData()
    {
        descripStrID = 0;
        shipArchetype = 0;
        money = 0;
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
        timeStamp = 0;
        position = default;
        orientation = Matrix3.Identity;
    }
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
        lastBase = 0;
        enteredBase = 0;
        location = 0;
        account = null;
        group = null;
        missionID = 0;
        missionSetBy = 0;
        launchBase = 0;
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
            PlayerData other = ServerModule.Current.Players[requester];
            if (other.tradePartner != 0)
            {
                ServerModule.Current.pClient.PlayerStopTradeRequest(other.tradePartner, ServerModule.Current.Players[other.client].ship);
                other.tradePartner = 0;
            }
        }
        tradeRequests.Clear();

        if (reputation != -1)
        {
            Reputation.Vibe.Free(reputation);
            reputation = -1;
        }

        accountName = "";
        characters.Clear();
        shipArchetype = 0;
        relativeHealth = 0.0f;
        equipDescList.equip.Clear();
        collisionGroups.Clear();
        commCostume = new Costume();
        voice = "";
        baseCostume = new Costume();
        position = default;
        orientation = Matrix3.Identity;
        money = 666;
        skipAutosave = false;
        saveCount = 0;
        if (account != null)
        {
            account.clients.RemoveAll(other => other == client);
        }
        client = 0;
        cheatLatch = false;

        equipIdMaker.Reset();
        system = 0;
        ship = 0;
        createdShip = 0;
        @base = 0;
        enteredBase = 0;
        lastBase = 0;
        location = 0;
        launchBase = 0;
        startingRing = new ID_String("NO WHERE");
        charFile.invalidate();
        group = null;
        missionSetBy = 0;
        visits.Clear();
    }

    public byte load(string? account_path, SLoginInfo info, uint client_id)
    {
        string accountID = info.account;

        account = ServerModule.Current.Players.FindAccountFromName(ref accountID);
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
            account.clients.Add(client_id);
        }

        accountName = accountID.Length > 39 ? accountID[..39] : accountID;

        byte result = LOGIN_NO_FOLDER;
        if (global::System.IO.Path.Exists(account_path))
        {
            string restartFile = SaveFileName(RESTART_NAME);
            bool restart = false;
            foreach (string file in ListFolder(account_path, "*", FILE_EXTENSION, LIST_ALL))
            {
                if (load_character(account_path, file))
                {
                    result = LOGIN_OK;
                    if (!restart && global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance.Equals(file, restartFile))
                    {
                        restart = true;
                    }
                }
            }

            if (SinglePlayer())
            {
                if (!restart && ServerModule.Current.Players.create_restart_file(account_path) && load_character(account_path, restartFile))
                {
                    result = LOGIN_OK;
                }
            }
            else
            {
                result = LOGIN_OK;
                SERVER_LOG($"Login on account {accountID} (\"{account_path}\")\n");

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
        lastBase = 0;
        location = 0;
        account = ServerModule.Current.Players.FindAccountFromName(ref accountID);
        launchBase = 0;
        return result;
    }

    public bool load_character(string? dir, string? file)
    {
        CHARACTER_ID id = new(file);
        CharacterData data = character_data(id);

        string path = MakePath(dir, file, null);
        if (read_character(path, data))
        {
            data.fileName = file!;
            return true;
        }

        SERVER_WARNING("Server/PlayerDB/PlayerData.cpp", 276, $"Failed to load saved game {path}");
        characters.Remove(id);
        return false;
    }

    public void reload_character(string? file)
    {
        string name = MakePath(null, file, IsMPServer() ? null : FILE_EXTENSION);
        string path = MakePath(GetAccountPath(accountName), name, null);

        CHARACTER_ID id = new(name);
        CharacterData data = character_data(id);
        if (read_character(path, data))
        {
            data.fileName = name;
            return;
        }
        characters.Remove(id);
    }

    public void get_character_list(FLPACKET_CHARACTERINFO info)
    {
        if (IsMPServer() && has_character())
        {
            save();
            ServerModule.Current.Players.cleanup(client);
        }

        foreach ((CHARACTER_ID id, CharacterData data) in characters)
        {
            CCharacterSet.CharacterInfo character = new CCharacterSet.CharacterInfo();

            character.id = id;
            character.isRestart = IsSaveFile(data.fileName, RESTART_NAME);
            character.isAutoSave = IsSaveFile(data.fileName, AUTOSAVE_NAME);
            character.inUse = played_by_other_client(id);
            character.name = data.name;
            character.description = data.description;
            character.descriptionIds = data.descripStrID;
            character.fileTimeLow = (uint)data.timeStamp;
            character.fileTimeHigh = (uint)(data.timeStamp >> 32);
            if (character.isAutoSave)
            {
                character.description = "";
                character.descriptionIds = AUTOSAVE_STRID;
            }
            character.shipArch = data.shipArchetype;
            character.money = (uint)data.money;
            character.hullStatus = data.hullStatus;
            character.equipment.CopyFrom(data.equipment);
            character.collisionGroups.Clear();
            character.collisionGroups.AddRange(data.collisionGroups);
            character.system = data.system;
            character.@base = data.@base;
            character.room = data.room;
            character.voice = CreateID(data.voice);
            character.rank = (uint)data.rank;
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

        info.failedSaves = saveCount;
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
            if (other != client && ServerModule.Current.Players[other].charFile == id)
            {
                return true;
            }
        }
        return false;
    }

    public void destroy_character(in CHARACTER_ID id, uint client_id)
    {
        if (played_by_other_client(id))
        {
            return;
        }

        if (charFile == id)
        {
            deselect_character(client_id);
        }

        if (!characters.TryGetValue(id, out CharacterData? found))
        {
            return;
        }

        string file = found.fileName;
        if (IsSaveFile(file, RESTART_NAME))
        {
            return;
        }

        string path = MakePath(GetAccountPath(accountName), file, null);
        file = AsciiLower(file);
        found.fileName = file;

        string fileName = file;
        ServerModule.Current.Players.DeleteCharacterFromID(ref fileName);
        DeleteFile(path);
        characters.Remove(id);

        if (!SinglePlayer())
        {
            SERVER_LOG($"Delete character on account {accountName} (\"{path}\")\n");
        }
    }

    public void deselect_character(uint client_id)
    {
        if (SinglePlayer() || !charFile.is_valid())
        {
            return;
        }

        PlayerData player = ServerModule.Current.Players[client_id];
        ServerModule.Current.Players.cleanup(client_id);
        SendControllerMessage((int)CONTROLLER_MSG_LOGOUT, client_id);
        if (player.group != null)
        {
            player.group.HandleClientLogout(client_id);
        }
        for (uint i = 1; i <= ServerModule.Current.Players.maxPlayers; i++)
        {
            if (ServerModule.Current.Players.is_valid(i) && i != client_id)
            {
                ServerModule.Current.pClient.PlayerIsLeavingServer(i, client_id);
            }
        }
        SendControllerMessage((int)CONTROLLER_MSG_LOGIN, client_id);
        charFile.invalidate();
    }

    public bool select_character(in CHARACTER_ID id, uint client_id)
    {
        PlayerData player = ServerModule.Current.Players[client_id];
        if (!characters.TryGetValue(id, out CharacterData? data) || played_by_other_client(id))
        {
            return false;
        }

        if (!SinglePlayer())
        {
            uint groupID = ServerModule.Current.Players.GetGroupID(client_id);

            if (charFile.is_valid())
            {
                ServerModule.Current.Players.cleanup(client_id);
                if (id != charFile)
                {
                    SendControllerMessage((int)CONTROLLER_MSG_LOGOUT, client_id);
                    if (player.group != null)
                    {
                        player.group.HandleClientLogout(client_id);
                        groupID = 0;
                    }
                    for (uint i = 1; i <= ServerModule.Current.Players.maxPlayers; i++)
                    {
                        if (ServerModule.Current.Players.is_valid(i) && i != client_id)
                        {
                            ServerModule.Current.pClient.PlayerIsLeavingServer(i, client_id);
                        }
                    }
                    SendControllerMessage((int)CONTROLLER_MSG_LOGIN, client_id);
                }
            }

            charFile = id;

            string name = data.name;
            uint maxPlayers = ServerModule.Current.Players.maxPlayers;
            for (uint i = 1; i <= maxPlayers; i++)
            {
                if (!ServerModule.Current.Players.is_valid(i))
                {
                    continue;
                }
                PlayerData other = ServerModule.Current.Players[i];
                if (!other.has_character())
                {
                    continue;
                }

                uint otherRank = 0;
                Reputation.Vibe.GetRank(other.get_reputation(), ref otherRank);
                uint otherGroupID = ServerModule.Current.Players.GetGroupID(i);
                if (i != client_id)
                {
                    ServerModule.Current.pClient.Send_FLPACKET_SERVER_PLAYERLIST(client_id, other.get_character_name(), i, true);
                    ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_PLAYER_GROUP(client_id, i, otherGroupID);
                    ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_PLAYER_RANK(client_id, i, otherRank);
                    ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_PLAYER_SYSTEM(client_id, i, other.system);
                }
                ServerModule.Current.pClient.Send_FLPACKET_SERVER_PLAYERLIST(i, name, client_id, false);
                ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_PLAYER_GROUP(i, client_id, groupID);
                ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_PLAYER_RANK(i, client_id, (uint)data.rank);
                ServerModule.Current.pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_PLAYER_SYSTEM(i, client_id, data.system);
            }
        }

        byte[] text = ReadSaveGame(MakePath(GetAccountPath(accountName), data.fileName, null)) ?? [];
        INI_Reader ini = new INI_Reader();
        ini.open_memory(text, (uint)text.Length);
        if (SinglePlayer())
        {
            LoadGameTime(ini);
        }

        @base = data.@base;
        lastBase = data.lastBase;
        location = data.room;
        if ((@base & ID_MASK) != 0)
        {
            lastBase = @base;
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
        Reputation.Vibe.Set(reputation, data.affiliation, (uint)data.rank, (byte)data.relations.Count,
            global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(data.relations), empty, empty, data.name);

        commCostume = data.commCostume;
        voice = data.voice;
        baseCostume = data.baseCostume;
        position = data.position;
        orientation = data.orientation;
        shipArchetype = data.shipArchetype;
        relativeHealth = data.hullStatus;
        equipDescList.CopyFrom(data.equipment);
        collisionGroups.Clear();
        collisionGroups.AddRange(data.collisionGroups);
        money = data.money;
        equipIdMaker.CopyFrom(data.equipIdMaker);
        saveCount = 0;
        location = 0;
        ship = 0;
        createdShip = 0;
        launchBase = 0;
        skipAutosave = false;
        startingRing = data.startingRing;
        rank = data.rank;
        weaponGroups = data.weaponGroups;
        CopyVisits(visits, data.visits);
        CopyFmtStrList(missionLog, data.missionLog);
        interfaceState = data.interfaceState;

        send_visits(client_id);
        ServerModule.Current.pClient.Send_FLPACKET_COMMON_SET_WEAPON_GROUP(client_id, weaponGroups);
        send_mission_log(client_id);
        ServerModule.Current.pClient.Send_FLPACKET_COMMON_SET_INTERFACE_STATE(client_id, interfaceState);

        ContentLoadData message = new ContentLoadData();
        message.client = client_id;
        message.ini = ini;
        SendControllerMessage((int)CONTROLLER_MSG_CHARACTER_LOADED, message);
        return true;
    }

    public bool create_character(SCreateCharacterInfo info)
    {
        string name = info.name;
        string encoded = EncodeName(name);
        string fileName = encoded + "." + FILE_EXTENSION;
        string path = MakePath(GetAccountPath(accountName), encoded, FILE_EXTENSION);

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
            string exe = global::System.IO.Path.Join(global::System.IO.Path.GetDirectoryName(global::System.Environment.ProcessPath),
                SinglePlayer() ? "NewCharacter.fl" : "MPNewCharacter.fl");

            byte[]? templ = ReadSaveGame(exe);
            INI_Reader ini = new INI_Reader();
            if (templ != null)
            {
                ini.open_memory(templ, (uint)templ.Length);
                if (faction != null && package != null && @base != null && pilot != null)
                {
                    while (ini.read_header())
                    {
                        writer.write_header(ini.get_header_ptr());
                        while (ini.read_value())
                        {
                            string? key = ini.get_name_ptr();
                            if (string.Equals(key, "%%Package%%", global::System.StringComparison.OrdinalIgnoreCase))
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
                                    if (item.is_equipped())
                                    {
                                        writer.write_string("equip", $"{equipment.get_id()}, {(string)item.get_hardpoint()}");
                                    }
                                    else
                                    {
                                        writer.write_string("cargo", global::System.FormattableString.Invariant($"{equipment.get_id()}, {item.get_count()}"));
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
                                if (value != null && value.StartsWith('%'))
                                {
                                    if (string.Equals(value, "%%Name%%", global::System.StringComparison.OrdinalIgnoreCase))
                                    {
                                        replaced = TextToHex(name);
                                        value = replaced;
                                    }
                                    else if (string.Equals(value, "%%Faction%%", global::System.StringComparison.OrdinalIgnoreCase))
                                    {
                                        value = faction.nickname;
                                    }
                                    else if (string.Equals(value, "%%Money%%", global::System.StringComparison.OrdinalIgnoreCase))
                                    {
                                        replaced = package.money.ToString(global::System.Globalization.CultureInfo.InvariantCulture);
                                        value = replaced;
                                    }
                                    else if (string.Equals(value, "%%Base_Costume%%", global::System.StringComparison.OrdinalIgnoreCase))
                                    {
                                        value = pilot.baseCostume;
                                    }
                                    else if (string.Equals(value, "%%Comm_Costume%%", global::System.StringComparison.OrdinalIgnoreCase))
                                    {
                                        value = pilot.commCostume;
                                    }
                                    else if (string.Equals(value, "%%Voice%%", global::System.StringComparison.OrdinalIgnoreCase))
                                    {
                                        value = pilot.voice;
                                    }
                                    else if (string.Equals(value, "%%Home_System%%", global::System.StringComparison.OrdinalIgnoreCase))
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
                                    else if (string.Equals(value, "%%Home_Base%%", global::System.StringComparison.OrdinalIgnoreCase))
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
                SERVER_LOG($"Create character on account {accountName} (\"{path}\")\n");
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

        @base = lastBase;
        CharacterData data = character_data(charFile);
        relativeHealth = data.baseHullStatus;
        collisionGroups.Clear();
        collisionGroups.AddRange(data.baseCollisionGroups);

        EquipDescList equipment = new EquipDescList();
        foreach (EquipDesc item in data.baseEquipment.equip)
        {
            if (item.is_equipped())
            {
                equipment.equip.Add(item.Clone());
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
                equipment.equip.Add(item.Clone());
            }
        }

        equipDescList.CopyFrom(equipment);
        data.baseEquipment.CopyFrom(equipDescList);
        data.equipment.CopyFrom(equipDescList);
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
            collisionGroups.Clear();
            if ((arch_id & ID_MASK) != 0)
            {
                Archetype.Ship? archetype = Archetype.GetShip(arch_id);
                if (archetype != null)
                {
                    archetype.get_undamaged_collision_group_list(collisionGroups);
                }
                else
                {
                    SERVER_ERROR("Server/PlayerDB/PlayerData.cpp", 858, $"Error retrieving ship type {arch_id}");
                }
            }
        }

        shipArchetype = arch_id;
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_SETSHIPARCH(client, arch_id);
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
            ServerModule.Current.pClient.Send_FLPACKET_SERVER_SETHULLSTATUS(client, status);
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
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_SETEQUIPMENT(client, equipment);
        SendControllerMessage((int)CONTROLLER_MSG_PLAYER_CHANGED, client);
    }

    public List<CollisionGroupDesc> get_collision_groups()
    {
        return collisionGroups;
    }

    public void set_collision_groups(List<CollisionGroupDesc> groups)
    {
        collisionGroups.Clear();
        collisionGroups.AddRange(groups);
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_SETCOLLISIONGROUPS(client, collisionGroups);
    }

    public void set_group_health(ushort id, float health)
    {
        foreach (ref CollisionGroupDesc group in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(collisionGroups))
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
            ServerModule.Current.pClient.Send_FLPACKET_SERVER_SETADDITEM(client, (uint)result, item);
        }
        SendControllerMessage((int)CONTROLLER_MSG_PLAYER_CHANGED, client);
        return id;
    }

    public void modify_item(ushort id, in CacheString hardpoint, int count, float status, bool equipped)
    {
        if (!has_character())
        {
            return;
        }

        EquipDesc? item = equipDescList.find_equipment_item(id);
        if (item == null)
        {
            SERVER_ERROR("Server/PlayerDB/PlayerData.cpp", 986, global::System.FormattableString.Invariant(
                $"PlayerData::modify_item(): CLI({client}) ID(0x{id:X}) NEW_STATUS({status:F6}). Couldn't find item, expect strange inventory behavior"));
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
            ServerModule.Current.pClient.Send_FLPACKET_SERVER_SETREMOVEITEM(client, (uint)result, id, (uint)count);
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
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_SETCASH(client, (uint)amount);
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
        ServerModule.Current.pClient.Send_FLPACKET_SERVER_SETCASH(client, (uint)cash);
        SendControllerMessage((int)CONTROLLER_MSG_PLAYER_CHANGED, client);
    }

    public int get_rank()
    {
        return rank;
    }

    private const string get_character_name_BAD_NAME = ">>>BAD   NAME<<<";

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

    public void add_visit(uint id, VisitFlags flags)
    {
        newVisits.Add(new VisitEntry() { id = id, flags = flags });
    }

    public CharacterData character_data(in CHARACTER_ID id)
    {
        if (!characters.TryGetValue(id, out CharacterData? data))
        {
            data = new CharacterData();
            characters.Add(id, data);
        }
        return data;
    }

    public void set_visit(uint id, VisitFlags flags)
    {
        if (visits.TryGetValue(id, out VisitFlags old))
        {
            flags |= old;
        }
        visits[id] = flags;
    }

    public bool visit_allowed(uint id, VisitFlags flags)
    {
        if (visits.TryGetValue(id, out VisitFlags old))
        {
            flags |= old;
        }
        return !((flags & VisitFlags.WRECK) != 0 && (flags & VisitFlags.WRECK_LOOTED) != 0);
    }

    public void flush_visits()
    {
        foreach (VisitEntry visit in newVisits)
        {
            set_visit(visit.id, visit.flags | VisitFlags.WRECK_LOOTED);
        }
        newVisits.Clear();
    }

    public void send_visits(uint to)
    {
        List<VisitEntry> list = new(visits.Count);
        foreach ((uint id, VisitFlags flags) in visits)
        {
            list.Add(new VisitEntry() { id = id, flags = flags });
        }
        ServerModule.Current.pClient.Send_FLPACKET_COMMON_SET_VISITED_STATE(to, list);
    }

    public void set_weapon_groups(string? groups)
    {
        weaponGroups = groups;
    }

    public void set_mission_log(MissionLogData log)
    {
        if (log.type == 0)
        {
            missionLog.Clear();
        }
        else if (log.type == 1)
        {
            foreach (FmtStr text in log.entries)
            {
                missionLog.Insert(0, text.Clone());
            }
        }
    }

    public void send_mission_log(uint to)
    {
        MissionLogData log = new MissionLogData();
        log.type = 1;
        CopyFmtStrList(log.entries, missionLog);
        ServerModule.Current.pClient.Send_FLPACKET_COMMON_SET_MISSION_LOG(to, log);
    }

    public void request_trade(uint other)
    {
        stop_trade_request(true);

        PlayerData partner = ServerModule.Current.Players[other];
        if (partner.client != 0)
        {
            partner.tradeRequests.Add(client);
            tradePartner = other;
            ServerModule.Current.pClient.PlayerRequestTrade(other, ship);
        }
    }

    public void stop_trade_request(bool remove)
    {
        if (tradePartner == 0)
        {
            return;
        }

        ServerModule.Current.pClient.PlayerStopTradeRequest(tradePartner, ServerModule.Current.Players[client].ship);
        if (remove)
        {
            ServerModule.Current.Players[tradePartner].tradeRequests.RemoveAll(requester => requester == client);
        }
        tradePartner = 0;
    }

    public void terminate_trade()
    {
        if (tradeOffer != null)
        {
            ServerModule.Current.Server.TerminateTrade(client, TradeResult.STOPPED);
        }
    }
}

internal static partial class PlayerData_cpp
{
    internal static bool CompareCharacters(CCharacterSet.CharacterInfo? a, CCharacterSet.CharacterInfo? b)
    {
        if (a.isRestart != b.isRestart)
        {
            return a.isRestart;
        }
        if (a.isAutoSave != b.isAutoSave)
        {
            return a.isAutoSave;
        }
        return ((ulong)a.fileTimeHigh << 32 | a.fileTimeLow) > ((ulong)b.fileTimeHigh << 32 | b.fileTimeLow);
    }

    internal static string SaveFileName(string? name)
    {
        return name + "." + FILE_EXTENSION;
    }

    internal static bool IsSaveFile(string? file, string? name)
    {
        return global::Liberty.Files.Text.AsciiLowerCaseComparer.Instance.Equals(SaveFileName(name), file);
    }

    internal static void CopyFmtStrList(List<FmtStr> to, List<FmtStr> from)
    {
        if (!object.ReferenceEquals(to, from))
        {
            to.Clear();
            foreach (FmtStr text in from)
            {
                to.Add(text.Clone());
            }
        }
    }

    internal static void CopyVisits(SortedDictionary<uint, VisitFlags> to, SortedDictionary<uint, VisitFlags> from)
    {
        if (!object.ReferenceEquals(to, from))
        {
            to.Clear();
            foreach ((uint id, VisitFlags flags) in from)
            {
                to.Add(id, flags);
            }
        }
    }
}
