
namespace Liberty.Game.Server;
using static Liberty.Game.Server.CharacterFile_cpp;

public partial class PlayerData
{
    public bool read_character(string? path, CharacterData data)
    {
        SaveGameReader file = new SaveGameReader();
        if (!file.open(path))
        {
            return false;
        }

        bool found = false;
        using INI_Reader ini = new INI_Reader();
        ini.open_memory(CRuntime.Ansi(file.text()), file.size());
        while (ini.read_header())
        {
            RefreshLoadingProgress();
            if (!ini.is_header("Player"))
            {
                continue;
            }

            found = true;
            data.position = default;
            data.orientation = Matrix3.Identity;
            data.system = 0;
            data.@base = 0;
            data.room = 0;
            data.description = "";
            data.descripStrID = 0;
            data.money = 1968;
            data.interfaceState = 3;
            data.weaponGroups = "";
            data.visits.clear();
            CostumeReader commCostume = new CostumeReader(ref data.commCostume);
            CostumeReader baseCostume = new CostumeReader(ref data.baseCostume);

            int comment = 0;
            while (ini.read_value())
            {
                if (ini.is_value("/*"))
                {
                    comment++;
                }
                else if (ini.is_value("*/"))
                {
                    comment--;
                }
                if (comment > 0)
                {
                    continue;
                }

                if (ini.is_value("name"))
                {
                    data.name = HexToText(ini.get_value_string());
                }
                else if (ini.is_value("description"))
                {
                    data.description = HexToText(ini.get_value_string());
                }
                else if (ini.is_value("descrip_strid"))
                {
                    data.descripStrID = (uint)ini.get_value_int(0);
                }
                else if (ini.is_value("tstamp"))
                {
                    if (ini.is_value_empty(0) || ini.is_value_empty(1))
                    {
                        data.timeStamp.dwHighDateTime = 0;
                        data.timeStamp.dwLowDateTime = 0;
                    }
                    else
                    {
                        data.timeStamp.dwHighDateTime = (uint)ini.get_value_int(0);
                        data.timeStamp.dwLowDateTime = (uint)ini.get_value_int(1);
                    }
                }
                else if (ini.is_value("ship_archetype"))
                {
                    data.shipArchetype = CRuntime.strtoul(ini.get_value_string(), 10);
                    if (data.shipArchetype == 0)
                    {
                        data.shipArchetype = Archetype.GetShipID(new ID_String(ini.get_value_string()));
                    }
                    Archetype.Ship? ship = Archetype.GetShip(data.shipArchetype);
                    if (ship != null)
                    {
                        ship.get_undamaged_collision_group_list(data.collisionGroups);
                        ship.get_undamaged_collision_group_list(data.baseCollisionGroups);
                    }
                }
                else if (ini.is_value("system"))
                {
                    data.system = Universe.get_system_id(ini.get_value_string());
                    if (data.system == 0)
                    {
                        SERVER_ERROR("Server/PlayerDB/CharacterFile.cpp", 439, "game (%s) has invalid system name (%s) in player file (%s)\n", ini.get_file_name(),
                            ini.get_value_string(), path);
                    }
                }
                else if (ini.is_value("base"))
                {
                    data.@base = Universe.get_base_id(ini.get_value_string());
                    if (data.@base == 0)
                    {
                        SERVER_ERROR("Server/PlayerDB/CharacterFile.cpp", 448, "game (%s) has invalid base name (%s) in player file (%s)\n", ini.get_file_name(),
                            ini.get_value_string(), path);
                    }
                }
                else if (ini.is_value("last_base"))
                {
                    data.lastBase = Universe.get_base_id(ini.get_value_string());
                    if (data.lastBase == 0)
                    {
                        SERVER_ERROR("Server/PlayerDB/CharacterFile.cpp", 457, "game (%s) has invalid last_base name (%s) in player file (%s)\n", ini.get_file_name(),
                            ini.get_value_string(), path);
                    }
                }
                else if (ini.is_value("location"))
                {
                    data.room = (uint)ini.get_value_int(0);
                }
                else if (ini.is_value("rank"))
                {
                    data.rank = ini.get_value_int(0);
                }
                else if (ini.is_value("group") || ini.is_value("initial_rep"))
                {
                    CharacterRelationCopier copier = new CharacterRelationCopier(data, Reputation.get_id(Text.Fit(ini.get_value_string(), 16 - 1)));
                    data.relations.clear();
                    Reputation.enumerate(copier);
                }
                else if (ini.is_value("rep_group"))
                {
                    data.affiliation = Reputation.get_id(Text.Fit(ini.is_value_empty(0) ? "" : ini.get_value_string(0), 16 - 1));
                }
                else if (ini.is_value("house"))
                {
                    Reputation.Relation relation = new Reputation.Relation();
                    relation.feelings = ini.get_value_float(0);
                    relation.group = Reputation.get_id(Text.Fit(ini.get_value_string(1), 16 - 1));
                    data.relations.push_back(relation);
                }
                else if (ini.is_value("voice"))
                {
                    data.voice = ini.get_value_string();
                }
                else if (commCostume.read(ini, "com_") || baseCostume.read(ini, null))
                {
                }
                else if (ini.is_value("money"))
                {
                    data.money = FloatToInt(ini.get_value_float(0));
                }
                else if (ini.is_value("num_kills"))
                {
                    data.numKills = FloatToInt(ini.get_value_float(0));
                }
                else if (ini.is_value("num_misn_successes"))
                {
                    data.numMissionSuccesses = FloatToInt(ini.get_value_float(0));
                }
                else if (ini.is_value("num_misn_failures"))
                {
                    data.numMissionFailures = FloatToInt(ini.get_value_float(0));
                }
                else if (ini.is_value("pos"))
                {
                    data.position.X = ini.get_value_float(0);
                    data.position.Y = ini.get_value_float(1);
                    data.position.Z = ini.get_value_float(2);
                }
                else if (ini.is_value("rotate"))
                {
                    Vector angles = default;
                    angles.X = ini.get_value_float(0);
                    angles.Y = ini.get_value_float(1);
                    angles.Z = ini.get_value_float(2);
                    data.orientation = EulerMatrix(angles);
                }
                else if (ini.is_value("starting_ring"))
                {
                    data.startingRing = new ID_String(ini.get_value_string());
                }
                else if (ini.is_value("equip") || ini.is_value("base_equip") || ini.is_value("cargo") ||
                    ini.is_value("base_cargo"))
                {
                    bool atBase = ini.is_value("base_equip") || ini.is_value("base_cargo");
                    bool cargo = ini.is_value("cargo") || ini.is_value("base_cargo");
                    EquipDescList list = atBase ? data.baseEquipment : data.equipment;
                    list.equip.push_back(new EquipDesc());
                    if (cargo)
                    {
                        Loadout.ReadCargoLine(ini, list.equip.back());
                    }
                    else
                    {
                        Loadout.ReadEquipLine(ini, list.equip.back());
                    }
                    list.equip.back().set_id(data.equipIdMaker.CreateEquipID());
                }
                else if (ini.is_value("collision_group"))
                {
                    ReadCollisionGroup(ini, data.shipArchetype, data.collisionGroups);
                }
                else if (ini.is_value("base_collision_group"))
                {
                    ReadCollisionGroup(ini, data.shipArchetype, data.baseCollisionGroups);
                }
                else if (ini.is_value("wg"))
                {
                    data.weaponGroups += ini.get_line_ptr();
                    data.weaponGroups += "\n";
                }
                else if (ini.is_value("hull_status"))
                {
                    data.hullStatus = ini.get_value_float(0);
                }
                else if (ini.is_value("base_hull_status"))
                {
                    data.baseHullStatus = ini.get_value_float(0);
                }
                else if (ini.is_value("visit"))
                {
                    uint id = (uint)ini.get_value_int(0);
                    sbyte flags = (sbyte)ini.get_value_int(1);
                    data.visits[id] = flags;
                }
                else if (ini.is_value("interface"))
                {
                    data.interfaceState = ini.get_value_int(0);
                }
                else if (ini.is_value("log"))
                {
                    int index = 0;
                    data.missionLog.push_back(read_fmtstr(ini, ref index));
                }
            }
        }

        if (MakeLocationID(data.@base, "Deck2") == data.room)
        {
            data.room = MakeLocationID(data.@base, "Deck");
        }
        return found;
    }

    public FmtStr read_fmtstr(INI_Reader ini, ref int index, int depth = 0)
    {
        int values = (int)ini.get_num_parameters();
        uint strid = (uint)ini.get_value_int((uint)index++);
        int count = ini.get_value_int((uint)index++);

        FmtStr text = new FmtStr();
        text.begin_mad_lib(strid);
        text.end_mad_lib();
        for (int i = count; i > 0 && index + 3 <= values; i--)
        {
            object? value = (uint)ini.get_value_int((uint)index++);
            ushort type = (ushort)ini.get_value_int((uint)index++);
            byte flags = (byte)ini.get_value_int((uint)index++);

            if (type == FMTSTR_VAL_FMTSTR)
            {
                if (depth == FmtStr.MAX_NESTING)
                {
                    index = values;
                    break;
                }
                value = read_fmtstr(ini, ref index, depth + 1);
            }
            else if (type == FMTSTR_VAL_NAV_MARKER)
            {
                value = new FmtStr.NavMarker();
            }
            text.append(new FmtStr.Val(type, value, flags));
        }
        return text;
    }
}

public partial class PlayerDB
{
    public void ReadCharacterName(string? file, ref string name)
    {
        SaveGameReader save = new SaveGameReader();
        if (save.open(file))
        {
            using INI_Reader ini = new INI_Reader();
            ini.open_memory(CRuntime.Ansi(save.text()), save.size());
            while (ini.read_header())
            {
                if (!ini.is_header("Player"))
                {
                    continue;
                }
                int comment = 0;
                while (ini.read_value())
                {
                    if (ini.is_value("/*"))
                    {
                        comment++;
                    }
                    else if (ini.is_value("*/"))
                    {
                        comment--;
                    }
                    if (comment <= 0 && ini.is_value("name"))
                    {
                        name = HexToText(ini.get_value_string());
                        return;
                    }
                }
            }
        }
        name = "";
    }
}

public partial class PlayerData
{
    public void write_fmtstr(ref string line, FmtStr text)
    {
        int count = 0;
        for (FmtStr.Val? val = text.vals; val != null; val = val.next)
        {
            count++;
        }

        AppendFormat(ref line, "%u, %u", text.strid, (uint)count);
        for (FmtStr.Val? val = text.vals; val != null; val = val.next)
        {
            bool pointer = val.type == FMTSTR_VAL_FMTSTR || val.type == FMTSTR_VAL_NAV_MARKER;
            AppendFormat(ref line, ", %u, %u, %u", pointer ? 0u : (uint)(val.value ?? 0u),
                (uint)val.type, (uint)val.flags);
            if (val.type == FMTSTR_VAL_FMTSTR)
            {
                line += ",";
                write_fmtstr(ref line, (FmtStr)val.value!);
            }
        }
    }

    public bool write_save(string? file, string? description, uint strid)
    {
        if (!SinglePlayer())
        {
            if (cheatLatch)
            {
                return false;
            }
            CheatReason reason = FindCheat(this);
            if (reason != CHEAT_NONE)
            {
                report_cheat((int)reason);
                cheatLatch = true;
                send_null_packet();
                return false;
            }
        }

        if (!SinglePlayer() && relativeHealth <= 0.0f)
        {
            reload_ship_data();
        }
        flush_visits();

        string path = "";
        string temp;
        GetAccountPath(ref path, accountName);
        temp = Text.Fit(CFormat.Sprintf("%s\\temp.fl", GetAccountsPath()), CRuntime.MAX_PATH - 1);
        MakePath(ref path, path, file, IsMPServer() ? null : FILE_EXTENSION);
        string target = SinglePlayer() ? path : temp;

        using SaveGameWriter writer = new SaveGameWriter();
        if (!writer.open(target))
        {
            SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 734, "Failed to open %s for writing", target);
            return false;
        }
        string saved = lastSaveFile;
        CopyTruncated(ref saved, CRuntime.MAX_PATH, target);
        lastSaveFile = saved;

        string buffer;
        writer.write_header("Player");
        if (description != null)
        {
            writer.write_string("description", TextToHex(description));
        }
        if (strid != 0)
        {
            writer.write_uint("descrip_strid", strid);
        }
        writer.write_line(null);

        global::System.DateTime systemTime;
        FILETIME fileTime;
        systemTime = CRuntime.GetLocalTime();
        fileTime = CRuntime.SystemTimeToFileTime(systemTime);
        buffer = Text.Fit(CFormat.Sprintf("%lu,%lu", fileTime.dwHighDateTime, fileTime.dwLowDateTime), 1024 - 1);
        writer.write_string("tstamp", buffer);

        StdVector<Reputation.Relation> relations = new StdVector<Reputation.Relation>((int)(Reputation.group_count() + 1));
        FmtStr firstName = new FmtStr();
        FmtStr lastName = new FmtStr();
        string? name = null;
        uint affiliation = unchecked((uint)-1);
        uint vibeRank = 0;
        byte relationCount = 0;
        Reputation.Vibe.Get(reputation, ref affiliation, ref vibeRank, ref relationCount, relations.data(), firstName, lastName, ref name);
        writer.write_string("name", TextToHex(name != null ? name : ""));
        if (SinglePlayer())
        {
            vibeRank = (uint)rank;
        }
        writer.write_uint("rank", vibeRank);
        for (uint i = 0; i < relationCount; i++)
        {
            string nickname = "";
            Reputation.get_nickname(ref nickname, relations[(int)i].group);
            buffer = Text.Fit(CFormat.Sprintf("%s, %s", new SaveNumber(relations[(int)i].feelings).text, nickname), 1024 - 1);
            writer.write_string("house", buffer);
        }
        if (affiliation != unchecked((uint)-1))
        {
            string nickname = "";
            Reputation.get_nickname(ref nickname, affiliation);
            writer.write_string("rep_group", nickname);
        }

        writer.write_int("money", money);
        writer.write_int("num_kills", numKills);
        writer.write_int("num_misn_successes", numMissionSuccesses);
        writer.write_int("num_misn_failures", numMissionFailures);
        writer.write_line(null);

        writer.write_string("voice", voice);
        WriteCostume(writer, "com_", commCostume);
        WriteCostume(writer, "", baseCostume);
        writer.write_line(null);

        Universe.ISystem? systemInfo = Universe.get_system(system);
        if (systemInfo != null)
        {
            writer.write_string("system", systemInfo.get_nickname());
        }

        if (ship == 0 && (@base & ID_MASK) == 0)
        {
            @base = unknown3F0;
        }

        Vector shipPosition = new Vector(0.0f, 0.0f, 0.0f);
        Matrix3 shipOrientation = default;
        shipOrientation = Matrix3.Identity;

        Universe.IBase? baseInfo = Universe.get_base(@base);
        if (baseInfo != null)
        {
            writer.write_string("base", baseInfo.get_nickname());
            writer.write_line(null);

            if (!SinglePlayer())
            {
                CharacterData data = characters[charFile];
                data.baseHullStatus = relativeHealth;
                data.baseCollisionGroups.CopyFrom(collisionGroups);
                data.baseEquipment.CopyFrom(equipDescList);
            }
        }
        else if (GetObjRW(ship) is IObjRW @object)
        {
            if (!SinglePlayer())
            {
                CShip? shipObject = CObjectCast<CShip>(@object.cobject());
                CRemotePhysicsController? controller =
                    shipObject != null ? shipObject.controller as CRemotePhysicsController : null;
                if (controller != null)
                {
                    shipPosition = controller.CRemotePhysicsSimulation_state.sampleCount != 0 ? controller.CRemotePhysicsSimulation_state.position.samples[0] : @object.get_position();
                }
            }
            else
            {
                shipPosition = @object.get_position();
            }
            buffer = Text.Fit(CFormat.Sprintf("%s,%s,%s", new SaveNumber(shipPosition.X).text, new SaveNumber(shipPosition.Y).text,
                new SaveNumber(shipPosition.Z).text), 1024 - 1);
            writer.write_string("pos", buffer);

            shipOrientation = @object.get_orientation();
            float x;
            float y;
            float z;
            EulerAngles.FromMatrix(out x, out y, out z, shipOrientation, false);
            buffer = Text.Fit(CFormat.Sprintf("%s,%s,%s", new SaveNumber(x * DEGREES_PER_RADIAN).text,
                new SaveNumber(y * DEGREES_PER_RADIAN).text, new SaveNumber(z * DEGREES_PER_RADIAN).text), 1024 - 1);
            writer.write_string("rotate", buffer);
            writer.write_line(null);
        }

        if (location != 0)
        {
            writer.write_uint("location", location);
        }

        Archetype.Ship? shipArch = shipArchetype != 0 ? Archetype.GetShip(shipArchetype) : null;
        if (shipArch != null)
        {
            buffer = Text.Fit(CFormat.Sprintf("%u", shipArch.get_id()), 1024 - 1);
            writer.write_string("ship_archetype", buffer);
            if (relativeHealth < 1.0f)
            {
                writer.write_float("hull_status", relativeHealth);
            }
            WriteCollisionGroups(writer, shipArch, collisionGroups, "collision_group", true);
            writer.write_line(null);
        }
        WriteEquipment(writer, equipDescList, "cargo", "equip", SinglePlayer());
        writer.write_line(null);

        Universe.IBase? lastBase = Universe.get_base(unknown3F0);
        if (!SinglePlayer() && lastBase != null)
        {
            CharacterData data = characters[charFile];
            writer.write_string("last_base", lastBase.get_nickname());
            writer.write_line(null);
            writer.write_float("base_hull_status", data.baseHullStatus);
            WriteCollisionGroups(writer, Archetype.GetShip(shipArchetype), data.baseCollisionGroups, "base_collision_group",
                false);
            writer.write_line(null);
            WriteEquipment(writer, data.baseEquipment, "base_cargo", "base_equip", false);
            writer.write_line(null);
        }

        writer.write_line(weaponGroups);
        writer.write_line(null);
        foreach (ref var visit in visits)
        {
            buffer = Text.Fit(CFormat.Sprintf("%u, %u", visit.first, (int)(byte)visit.second), 1024 - 1);
            writer.write_string("visit", buffer);
        }
        writer.write_line(null);
        foreach (FmtStr text in missionLog)
        {
            string line = "";
            write_fmtstr(ref line, text);
            writer.write_string("log", line);
        }
        writer.write_line(null);
        writer.write_uint("interface", (uint)interfaceState);
        writer.write_line(null);

        ContentSaveData message = new ContentSaveData();
        message.client = client;
        message.file = writer.file();
        SendControllerMessage((int)CONTROLLER_MSG_WRITE_SAVE, message);
        if (SinglePlayer())
        {
            SaveGameTime(writer);
        }

        if (writer.failed())
        {
            SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 933, "Error writing %s\n", target);
            writer.close();
            CRuntime._unlink(target);
            return false;
        }

        writer.close();

        if (!SinglePlayer())
        {
            CRuntime._unlink(path);
            CRuntime.rename(temp, path);

            CharacterData data = characters[charFile];
            data.hullStatus = relativeHealth;
            data.equipment.CopyFrom(equipDescList);
            data.equipIdMaker.CopyFrom(equipIdMaker);
            data.collisionGroups.CopyFrom(collisionGroups);
            data.money = money;
            data.numKills = numKills;
            data.numMissionSuccesses = numMissionSuccesses;
            data.numMissionFailures = numMissionFailures;
            data.rank = (int)vibeRank;
            data.visits.CopyFrom(visits);
            data.weaponGroups = weaponGroups;
            data.@base = @base;
            data.lastBase = unknown3F0;
            data.position = shipPosition;
            data.orientation = shipOrientation;
            data.shipArchetype = shipArchetype;
            data.room = location;
            data.system = system;
            PlayerData_cpp.CopyFmtStrList(data.missionLog, missionLog);
            data.startingRing = unknown414;
            data.commCostume = commCostume;
            data.voice = voice;
            data.baseCostume = baseCostume;
            data.interfaceState = interfaceState;
            data.relations.clear();
            for (uint i = 0; i < relationCount; i++)
            {
                data.relations.push_back(relations[(int)i]);
            }

            if (account != null)
            {
                foreach (uint other in account.clients)
                {
                    var copy = Players[other].characters.find(charFile);
                    if (other != client && copy != Players[other].characters.end())
                    {
                        copy.Value.second.CopyFrom(data);
                    }
                }
            }
        }
        return true;
    }
}

public partial class PlayerData
{
    public bool save()
    {
        if (IsMPServer())
        {
            if (!has_character() || system == 0)
            {
                return false;
            }
            var it = characters.find(charFile);
            if (it == characters.end())
            {
                return false;
            }

            string date = "";
            string time = "";
            string text = "";
            time = CRuntime._strtime();
            date = CRuntime._strdate();
            text = Text.Fit(CFormat.Swprintf("%S %S", date, time), 256 - 1);
            return write_save(it.Value.second.fileName, text, 0);
        }

        bool allowed = true;
        if ((@base & ID_MASK) != 0)
        {
            Universe.IBase? baseInfo = Universe.get_base(@base);
            if (baseInfo != null && baseInfo.is_autosave_forbidden())
            {
                allowed = false;
            }
        }
        if (!skipAutosave && allowed)
        {
            CHARACTER_ID name = new CHARACTER_ID();
            PlayerData_cpp.CopyCharFilename(ref name, AUTOSAVE_NAME);
            return save_game(name, null, AUTOSAVE_STRID);
        }
        skipAutosave = false;
        return false;
    }

    public byte save(uint strid)
    {
        CHARACTER_ID name = new CHARACTER_ID();
        byte result = save_game(name, null, strid) ? (byte)1 : (byte)0;
        if (result != 0)
        {
            string path = "";
            string file = "";
            GetAccountPath(ref path, accountName);
            MakePath(ref file, path, AUTOSAVE_NAME, FILE_EXTENSION);
            result = CRuntime.CopyFile(lastSaveFile, file, false) ? (byte)1 : (byte)0;
        }
        return result;
    }

    public bool save_game(in CHARACTER_ID name, string? description, uint strid)
    {
        string file = "";
        if (name.charFilename[0] != 0)
        {
            CHARACTER_ID copy = name;
            string copyText = CRuntime.FromAnsi(global::System.Runtime.InteropServices.MemoryMarshal.Cast<sbyte, byte>((global::System.ReadOnlySpan<sbyte>)copy.charFilename));
            int dot = copyText.IndexOf('.');
            if (dot != -1)
            {
                copyText = copyText.Substring(0, dot);
            }
            file = copyText;
        }
        else
        {
            string dir = "";
            GetAccountPath(ref dir, accountName);

            short number = (short)CRuntime.rand();
            for (int tries = 1; tries <= 200; tries++, number++)
            {
                string candidate;
                string path = "";
                candidate = Text.Fit(CFormat.Sprintf("Save%04x", (int)number), CRuntime.MAX_PATH - 1);
                MakePath(ref path, dir, candidate, FILE_EXTENSION);
                if (!global::System.IO.Path.Exists(path) && global::System.IO.Directory.Exists(global::System.IO.Path.GetDirectoryName(path)))
                {
                    file = candidate;
                    break;
                }
            }
        }

        if (!write_save(file, description, strid))
        {
            saveCount++;
            return false;
        }
        reload_character(file);
        return true;
    }

    public void set_skip_autosave()
    {
        skipAutosave = true;
    }
}

public partial class PlayerDB
{
    public bool create_restart_file(string? dir)
    {
        string path = "";
        MakePath(ref path, dir, RESTART_NAME, FILE_EXTENSION);

        using SaveGameWriter writer = new SaveGameWriter();
        if (!writer.open(path))
        {
            SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 1131, "Failed to open '%s' for writing.\n", path);
            return false;
        }

        string file;
        string drive;
        string folder;
        file = Text.Fit(global::System.Environment.ProcessPath, CRuntime.MAX_PATH - 1);
        CRuntime._splitpath(file, out drive, out folder, out _, out _);
        file = CRuntime._makepath(drive, folder, "NewPlayer.fl", null);

        SaveGameReader player = new SaveGameReader();
        if (!player.open(file))
        {
            SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 1145, "Failed to open '%s' for reading.\n", file);
            writer.close();
            CRuntime._unlink(path);
            return false;
        }
        string? playerText = player.text();
        int playerEnd = playerText != null ? playerText.IndexOf('\0') : -1;
        writer.write_text(playerEnd >= 0 ? playerText!.Substring(0, playerEnd) : playerText);

        file = Text.Fit(DALib.Data.GetFileName(), CRuntime.MAX_PATH - 1);
        MakePath(ref file, file, initialWorld, null);
        CFile? world = CFile.fopen(file, "rt");
        if (world == null)
        {
            SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 1158, "Failed to open '%s' for reading.\n", file);
            writer.close();
            CRuntime._unlink(path);
            return false;
        }

        byte[] buffer = new byte[512];
        int count;
        do
        {
            count = CFile.fread(buffer, 1, buffer.Length, world);
            if (count != 0)
            {
                writer.write_data(buffer, count);
            }
        }
        while (count >= buffer.Length);
        CFile.fclose(world);
        writer.close();
        return true;
    }
}

internal static partial class CharacterFile_cpp
{
    public partial class SaveNumber
    {
        public SaveNumber(double value)
        {
            text = Text.Fit(CRuntime.LegacyFormatG(value), 32 - 1);
        }

        public string text { get; set => field = Text.Fit(value, 31); } = "";
    }

    internal static string lastSaveFile { get; set => field = Text.Fit(value, 259); } = "";
    internal const ushort FMTSTR_VAL_FMTSTR = 0x21;
    internal const ushort FMTSTR_VAL_NAV_MARKER = 0x4E;
    internal const float DEGREES_PER_RADIAN = 57.2957763671875f;

    public partial class BodyPartKey
    {
        public string? key;
        public CostumePart part;
    }

    public delegate ref uint CostumePart(ref Costume costume);

    internal static readonly BodyPartKey[] BODY_PARTS =
    [
        new() { key = "body", part = (ref Costume costume) => ref costume.body },
        new() { key = "head", part = (ref Costume costume) => ref costume.head },
        new() { key = "lefthand", part = (ref Costume costume) => ref costume.leftHand },
        new() { key = "righthand", part = (ref Costume costume) => ref costume.rightHand },
    ];

    internal static void WriteCostume(ISave? save, string? prefix, in Costume costume)
    {
        Costume parts = costume;
        for (int kind = 0; kind < BODY_PARTS.Length; kind++)
        {
            uint id = BODY_PARTS[kind].part(ref parts);
            if (id == 0)
            {
                continue;
            }
            bodypart? part = GetCostumeDescriptions().find_bodypart(kind, id);
            string? name = part != null ? part.get_name() : null;
            if (name != null)
            {
                string key;
                key = Text.Fit(CFormat.Sprintf("%s%s", prefix, BODY_PARTS[kind].key), 256 - 1);
                save.write_string(key, name);
            }
        }
    }

    public ref struct CostumeReader
    {
        public CostumeReader(ref Costume target)
        {
            costume = ref target;
            descriptions = GetCostumeDescriptions();
        }

        public bool read(INI_Reader ini, string? prefix)
        {
            string? key = ini.get_name_ptr();
            string? file = ini.get_file_name();
            if (prefix != null)
            {
                if (key.IndexOf(prefix, global::System.StringComparison.Ordinal) != 0)
                {
                    return false;
                }
                key = key.Substring(prefix.Length);
            }

            for (int kind = 0; kind < BODY_PARTS.Length; kind++)
            {
                if (string.CompareOrdinal(key, BODY_PARTS[kind].key) == 0)
                {
                    BODY_PARTS[kind].part(ref costume) = get_bodypart(kind, ini.get_value_string(), file);
                    return true;
                }
            }

            if (string.CompareOrdinal(key, "hair") == 0)
            {
                SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 147, "hair is no longer a valid bodypart in character (%s)\n", file);
            }
            else if (string.CompareOrdinal(key, "accessory") == 0)
            {
                uint id = get_accessory(ini.get_value_string(), file);
                if (costume.accessories < 8)
                {
                    costume.add_accessory(id);
                }
            }
            else if (string.CompareOrdinal(key, "costume") == 0)
            {
                descriptions.get_costume(ini.get_value_string(), ref costume);
            }
            else
            {
                return false;
            }
            return true;
        }

        private uint get_bodypart(int kind, string? name, string? file)
        {
            bodypart? part = descriptions.find_bodypart(kind, name);
            uint id = part != null ? part.id : 0;
            if (id == 0)
            {
                SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 177, "invalid costume part (%s) in (%s)\n", name, file);
            }
            return id;
        }

        private uint get_accessory(string? name, string? file)
        {
            accessory? part = descriptions.find_accessory(name);
            uint id = part != null ? part.id : 0;
            if (id == 0)
            {
                SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 188, "invalid accessory (%s) in character (%s)\n", name, file);
            }
            return id;
        }

        private ref Costume costume;
        private CostumeDescriptions? descriptions;
    }

    public partial class CharacterRelationCopier : Reputation.RepGroupCB
    {
        public CharacterRelationCopier(CharacterData target, uint group)
        {
            character = target;
            affiliation = group;
        }

        public override bool process(uint group)
        {
            Reputation.Relation relation = new Reputation.Relation();
            relation.group = group;
            relation.feelings = 0.0f;
            Reputation.get_feelings_towards(group, affiliation, ref relation.feelings);
            if (relation.feelings >= 1.0f)
            {
                relation.feelings = 0.95f;
            }
            character.relations.push_back(relation);
            return true;
        }

        public CharacterData character;
        public uint affiliation;
    }

    internal static void ReadCollisionGroup(INI_Reader ini, uint ship_archetype, StdList<CollisionGroupDesc> groups)
    {
        CacheString name = new CacheString(ini.get_value_string(0));
        if (ship_archetype == 0)
        {
            SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 230, "collision_group %s specified BEFORE ship. Skipping.", (string)name);
            return;
        }

        Archetype.Ship? ship = Archetype.GetShip(ship_archetype);
        Archetype.CollisionGroup? group = ship != null ? ship.get_group_by_name(name) : null;
        if (group == null)
        {
            SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 239, "collision_group(%s) not found on ship(%s). Skipping.", (string)name,
                ship != null ? ship.archID.get_string() : "");
            return;
        }

        foreach (ref CollisionGroupDesc desc in groups)
        {
            if (desc.id == group.id)
            {
                desc.health = ini.get_value_float(1);
                break;
            }
        }
    }

    internal static void WriteEquipment(SaveGameWriter writer, EquipDescList list, string? cargo_key, string? equip_key, bool all)
    {
        foreach (EquipDesc item in list.equip)
        {
            if (!all && item.get_temporary())
            {
                continue;
            }
            Archetype.Equipment? equipment = Archetype.GetEquipment(item.get_arch_id());
            if (equipment == null)
            {
                continue;
            }

            string line;
            if (!item.is_equipped())
            {
                if (item.get_status() == 1.0f)
                {
                    line = Text.Fit(CFormat.Sprintf("%u, %d, , , %d", equipment.get_id(), item.get_count(),
                        item.get_temporary() ? 1 : 0), 1024 - 1);
                }
                else
                {
                    line = Text.Fit(CFormat.Sprintf("%u, %d, , %s, %d", equipment.get_id(), item.get_count(),
                        new SaveNumber(item.get_status()).text, item.get_temporary() ? 1 : 0), 1024 - 1);
                }
                writer.write_string(cargo_key, line);
            }
            else
            {
                if (item.is_internal())
                {
                    line = Text.Fit(CFormat.Sprintf("%u, , %s", equipment.get_id(), new SaveNumber(item.get_status()).text), 1024 - 1);
                }
                else
                {
                    line = Text.Fit(CFormat.Sprintf("%u, %s, %s", equipment.get_id(),
                        (string)item.get_hardpoint(), new SaveNumber(item.get_status()).text), 1024 - 1);
                }
                writer.write_string(equip_key, line);
            }
        }
    }

    internal static void WriteCollisionGroups(SaveGameWriter writer, Archetype.Ship? ship, StdList<CollisionGroupDesc> groups, string? key, bool damaged)
    {
        foreach (ref CollisionGroupDesc desc in groups)
        {
            if (damaged && desc.health >= 1.0f)
            {
                continue;
            }
            Archetype.CollisionGroup? group = ship != null ? ship.get_group_by_id(desc.id) : null;
            if (group != null)
            {
                string line;
                line = Text.Fit(CFormat.Sprintf("%s, %s", (string)group.obj, new SaveNumber(desc.health).text), 1024 - 1);
                writer.write_string(key, line);
            }
        }
    }

    internal static void AppendFormat(ref string text, string? format, params object?[] args)
    {
        string buffer;
        buffer = Text.Fit(CFormat.Sprintf(format, args), 256 - 1);
        text += buffer;
    }
}
