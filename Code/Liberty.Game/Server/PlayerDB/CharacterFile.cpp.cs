using System.Collections.Generic;
using System.Collections.Immutable;

namespace Liberty.Game.Server;
using static Liberty.Game.Server.CharacterFile_cpp;

public partial class PlayerData
{
    public bool read_character(string? path, CharacterData data)
    {
        byte[]? text = ReadSaveGame(path);
        if (text == null)
        {
            return false;
        }

        bool found = false;
        INI_Reader ini = new INI_Reader();
        ini.open_memory(text, (uint)text.Length);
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
            data.visits.Clear();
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
                    data.timeStamp = ini.is_value_empty(0) || ini.is_value_empty(1) ? 0 :
                        (ulong)(uint)ini.get_value_int(0) << 32 | (uint)ini.get_value_int(1);
                }
                else if (ini.is_value("ship_archetype"))
                {
                    data.shipArchetype = LeadingNumber.Unsigned(ini.get_value_string());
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
                        SERVER_ERROR("Server/PlayerDB/CharacterFile.cpp", 439, $"game ({ini.get_file_name()}) has invalid system name ({ini.get_value_string()}) in player file ({path})\n");
                    }
                }
                else if (ini.is_value("base"))
                {
                    data.@base = Universe.get_base_id(ini.get_value_string());
                    if (data.@base == 0)
                    {
                        SERVER_ERROR("Server/PlayerDB/CharacterFile.cpp", 448, $"game ({ini.get_file_name()}) has invalid base name ({ini.get_value_string()}) in player file ({path})\n");
                    }
                }
                else if (ini.is_value("last_base"))
                {
                    data.lastBase = Universe.get_base_id(ini.get_value_string());
                    if (data.lastBase == 0)
                    {
                        SERVER_ERROR("Server/PlayerDB/CharacterFile.cpp", 457, $"game ({ini.get_file_name()}) has invalid last_base name ({ini.get_value_string()}) in player file ({path})\n");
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
                    CharacterRelationCopier copier = new CharacterRelationCopier(data, Reputation.get_id(ini.get_value_string()));
                    data.relations.Clear();
                    Reputation.enumerate(copier);
                }
                else if (ini.is_value("rep_group"))
                {
                    data.affiliation = Reputation.get_id(ini.is_value_empty(0) ? "" : ini.get_value_string(0));
                }
                else if (ini.is_value("house"))
                {
                    Reputation.Relation relation = new Reputation.Relation();
                    relation.feelings = ini.get_value_float(0);
                    relation.group = Reputation.get_id(ini.get_value_string(1));
                    data.relations.Add(relation);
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
                    list.equip.Add(new EquipDesc());
                    if (cargo)
                    {
                        Loadout.ReadCargoLine(ini, list.equip[^1]);
                    }
                    else
                    {
                        Loadout.ReadEquipLine(ini, list.equip[^1]);
                    }
                    list.equip[^1].set_id(data.equipIdMaker.CreateEquipID());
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
                    data.visits[id] = (VisitFlags)(byte)ini.get_value_int(1);
                }
                else if (ini.is_value("interface"))
                {
                    data.interfaceState = ini.get_value_int(0);
                }
                else if (ini.is_value("log"))
                {
                    int index = 0;
                    data.missionLog.Add(read_fmtstr(ini, ref index));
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
    public string ReadCharacterName(string? file)
    {
        byte[]? text = ReadSaveGame(file);
        if (text != null)
        {
            INI_Reader ini = new INI_Reader();
            ini.open_memory(text, (uint)text.Length);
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
                        return HexToText(ini.get_value_string());
                    }
                }
            }
        }
        return "";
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

        line += $"{text.strid}, {(uint)count}";
        for (FmtStr.Val? val = text.vals; val != null; val = val.next)
        {
            bool pointer = val.type == FMTSTR_VAL_FMTSTR || val.type == FMTSTR_VAL_NAV_MARKER;
            line += $", {(pointer ? 0u : (uint)(val.value ?? 0u))}, {(uint)val.type}, {(uint)val.flags}";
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

        string temp = GetAccountsPath() + "\\temp.fl";
        string path = MakePath(GetAccountPath(accountName), file, IsMPServer() ? null : FILE_EXTENSION);
        string target = SinglePlayer() ? path : temp;

        using SaveGameWriter writer = new SaveGameWriter();
        if (!writer.open(target))
        {
            SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 734, $"Failed to open {target} for writing");
            return false;
        }
        ServerModule.Current.lastSaveFile = target;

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

        global::System.DateTime now = global::System.DateTime.Now;
        now = now.AddTicks(-(now.Ticks % global::System.TimeSpan.TicksPerMillisecond));
        ulong fileTime = (ulong)global::System.DateTime.SpecifyKind(now, global::System.DateTimeKind.Utc).ToFileTimeUtc();
        writer.write_string("tstamp", $"{(uint)(fileTime >> 32)},{(uint)fileTime}");

        Reputation.Relation[] relations = new Reputation.Relation[Reputation.group_count() + 1];
        FmtStr firstName = new FmtStr();
        FmtStr lastName = new FmtStr();
        string? name = null;
        uint affiliation = unchecked((uint)-1);
        uint vibeRank = 0;
        byte relationCount = 0;
        Reputation.Vibe.Get(reputation, ref affiliation, ref vibeRank, ref relationCount, relations, firstName, lastName, ref name);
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
            writer.write_string("house", $"{SaveNumber(relations[(int)i].feelings)}, {nickname}");
        }
        if (affiliation != unchecked((uint)-1))
        {
            string nickname = "";
            Reputation.get_nickname(ref nickname, affiliation);
            writer.write_string("rep_group", nickname);
        }

        writer.write_int("money", money);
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
            @base = lastBase;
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
                CharacterData data = character_data(charFile);
                data.baseHullStatus = relativeHealth;
                data.baseCollisionGroups.Clear();
                data.baseCollisionGroups.AddRange(collisionGroups);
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
            writer.write_string("pos", $"{SaveNumber(shipPosition.X)},{SaveNumber(shipPosition.Y)},{SaveNumber(shipPosition.Z)}");

            shipOrientation = @object.get_orientation();
            float x;
            float y;
            float z;
            EulerAngles.FromMatrix(out x, out y, out z, shipOrientation, false);
            writer.write_string("rotate",
                $"{SaveNumber(x * DEGREES_PER_RADIAN)},{SaveNumber(y * DEGREES_PER_RADIAN)},{SaveNumber(z * DEGREES_PER_RADIAN)}");
            writer.write_line(null);
        }

        if (location != 0)
        {
            writer.write_uint("location", location);
        }

        Archetype.Ship? shipArch = shipArchetype != 0 ? Archetype.GetShip(shipArchetype) : null;
        if (shipArch != null)
        {
            writer.write_string("ship_archetype", $"{shipArch.get_id()}");
            if (relativeHealth < 1.0f)
            {
                writer.write_float("hull_status", relativeHealth);
            }
            WriteCollisionGroups(writer, shipArch, collisionGroups, "collision_group", true);
            writer.write_line(null);
        }
        WriteEquipment(writer, equipDescList, "cargo", "equip", SinglePlayer());
        writer.write_line(null);

        Universe.IBase? lastBaseObject = Universe.get_base(lastBase);
        if (!SinglePlayer() && lastBaseObject != null)
        {
            CharacterData data = character_data(charFile);
            writer.write_string("last_base", lastBaseObject.get_nickname());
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
        foreach ((uint id, VisitFlags flags) in visits)
        {
            writer.write_string("visit", $"{id}, {(byte)flags}");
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
            SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 933, $"Error writing {target}\n");
            writer.close();
            DeleteFile(target);
            return false;
        }

        writer.close();

        if (!SinglePlayer())
        {
            DeleteFile(path);
            try
            {
                global::System.IO.File.Move(temp, path);
            }
            catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
            {
            }

            CharacterData data = character_data(charFile);
            data.hullStatus = relativeHealth;
            data.equipment.CopyFrom(equipDescList);
            data.equipIdMaker.CopyFrom(equipIdMaker);
            data.collisionGroups.Clear();
            data.collisionGroups.AddRange(collisionGroups);
            data.money = money;
            data.rank = (int)vibeRank;
            PlayerData_cpp.CopyVisits(data.visits, visits);
            data.weaponGroups = weaponGroups;
            data.@base = @base;
            data.lastBase = lastBase;
            data.position = shipPosition;
            data.orientation = shipOrientation;
            data.shipArchetype = shipArchetype;
            data.room = location;
            data.system = system;
            PlayerData_cpp.CopyFmtStrList(data.missionLog, missionLog);
            data.startingRing = startingRing;
            data.commCostume = commCostume;
            data.voice = voice;
            data.baseCostume = baseCostume;
            data.interfaceState = interfaceState;
            data.relations.Clear();
            for (uint i = 0; i < relationCount; i++)
            {
                data.relations.Add(relations[(int)i]);
            }

            if (account != null)
            {
                foreach (uint other in account.clients)
                {
                    if (other != client && ServerModule.Current.Players[other].characters.TryGetValue(charFile, out CharacterData? copy))
                    {
                        copy.CopyFrom(data);
                    }
                }
            }
        }
        return true;
    }
}

public partial class PlayerData
{
    public void save()
    {
        if (IsMPServer())
        {
            if (!has_character() || system == 0)
            {
                return;
            }
            if (!characters.TryGetValue(charFile, out CharacterData? current))
            {
                return;
            }

            string text = global::System.DateTime.Now.ToString("MM'/'dd'/'yy HH':'mm':'ss", global::System.Globalization.CultureInfo.InvariantCulture);
            write_save(current.fileName, text, 0);
            return;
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
            CHARACTER_ID name = new CHARACTER_ID(AUTOSAVE_NAME);
            save_game(name, null, AUTOSAVE_STRID);
            return;
        }
        skipAutosave = false;
    }

    public void save(uint strid)
    {
        CHARACTER_ID name = new CHARACTER_ID();
        if (save_game(name, null, strid))
        {
            try
            {
                global::System.IO.File.Copy(ServerModule.Current.lastSaveFile, MakePath(GetAccountPath(accountName), AUTOSAVE_NAME, FILE_EXTENSION), overwrite: true);
            }
            catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
            {
            }
        }
    }

    public bool save_game(in CHARACTER_ID name, string? description, uint strid)
    {
        string file = "";
        if (name.is_valid())
        {
            file = name.file_name;
            int dot = file.IndexOf('.');
            if (dot != -1)
            {
                file = file.Substring(0, dot);
            }
        }
        else
        {
            string dir = GetAccountPath(accountName);

            short number = (short)GameRandom.Next(0x8000);
            for (int tries = 1; tries <= 200; tries++, number++)
            {
                string candidate = $"Save{(int)number:x4}";
                string path = MakePath(dir, candidate, FILE_EXTENSION);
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
        string path = MakePath(dir, RESTART_NAME, FILE_EXTENSION);

        using SaveGameWriter writer = new SaveGameWriter();
        if (!writer.open(path))
        {
            SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 1131, $"Failed to open '{path}' for writing.\n");
            return false;
        }

        string file = global::System.IO.Path.Join(global::System.IO.Path.GetDirectoryName(global::System.Environment.ProcessPath), "NewPlayer.fl");
        byte[]? player = ReadSaveGame(file);
        if (player == null)
        {
            SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 1145, $"Failed to open '{file}' for reading.\n");
            writer.close();
            DeleteFile(path);
            return false;
        }
        int playerEnd = global::System.Array.IndexOf(player, (byte)0);
        writer.write_data(player, playerEnd >= 0 ? playerEnd : player.Length);

        file = MakePath(global::Liberty.Files.FileSystems.DataFolder.Files.GetFileName(), ServerModule.Current.initialWorld, null);
        byte[] world;
        try
        {
            world = TextModeBytes(global::System.IO.File.ReadAllBytes(file));
        }
        catch (global::System.Exception exception) when (exception is global::System.IO.IOException or global::System.UnauthorizedAccessException)
        {
            SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 1158, $"Failed to open '{file}' for reading.\n");
            writer.close();
            DeleteFile(path);
            return false;
        }
        writer.write_data(world, world.Length);
        writer.close();
        return true;
    }
}

public sealed partial class ServerModule
{
    internal string lastSaveFile = "";
}

internal static partial class CharacterFile_cpp
{
    internal const ushort FMTSTR_VAL_FMTSTR = 0x21;
    internal const ushort FMTSTR_VAL_NAV_MARKER = 0x4E;
    internal const float DEGREES_PER_RADIAN = 57.2957763671875f;

    public sealed partial class BodyPartKey
    {
        public string? key { get; init; }
        public CostumePart part { get; init; }
    }

    public delegate ref uint CostumePart(ref Costume costume);

    internal static readonly ImmutableArray<BodyPartKey> BODY_PARTS =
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
                save.write_string(prefix + BODY_PARTS[kind].key, name);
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
                SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 147, $"hair is no longer a valid bodypart in character ({file})\n");
            }
            else if (string.CompareOrdinal(key, "accessory") == 0)
            {
                uint id = get_accessory(ini.get_value_string(), file);
                if (costume.accessories < Costume.MAX_ACCESSORIES)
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
                SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 177, $"invalid costume part ({name}) in ({file})\n");
            }
            return id;
        }

        private uint get_accessory(string? name, string? file)
        {
            accessory? part = descriptions.find_accessory(name);
            uint id = part != null ? part.id : 0;
            if (id == 0)
            {
                SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 188, $"invalid accessory ({name}) in character ({file})\n");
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
            character.relations.Add(relation);
            return true;
        }

        public CharacterData character;
        public uint affiliation;
    }

    internal static void ReadCollisionGroup(INI_Reader ini, uint ship_archetype, List<CollisionGroupDesc> groups)
    {
        CacheString name = new CacheString(ini.get_value_string(0));
        if (ship_archetype == 0)
        {
            SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 230, $"collision_group {((string)name)} specified BEFORE ship. Skipping.");
            return;
        }

        Archetype.Ship? ship = Archetype.GetShip(ship_archetype);
        Archetype.CollisionGroup? group = ship != null ? ship.get_group_by_name(name) : null;
        if (group == null)
        {
            SERVER_WARNING("Server/PlayerDB/CharacterFile.cpp", 239, $"collision_group({((string)name)}) not found on ship({(ship != null ? ship.archID.get_string() : "")}). Skipping.");
            return;
        }

        foreach (ref CollisionGroupDesc desc in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(groups))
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
                string status = item.get_status() == 1.0f ? "" : SaveNumber(item.get_status());
                line = global::System.FormattableString.Invariant(
                    $"{equipment.get_id()}, {item.get_count()}, , {status}, {(item.get_temporary() ? 1 : 0)}");
                writer.write_string(cargo_key, line);
            }
            else
            {
                if (item.is_internal())
                {
                    line = $"{equipment.get_id()}, , {SaveNumber(item.get_status())}";
                }
                else
                {
                    line = $"{equipment.get_id()}, {(string)item.get_hardpoint()}, {SaveNumber(item.get_status())}";
                }
                writer.write_string(equip_key, line);
            }
        }
    }

    internal static void WriteCollisionGroups(SaveGameWriter writer, Archetype.Ship? ship, List<CollisionGroupDesc> groups, string? key, bool damaged)
    {
        foreach (ref CollisionGroupDesc desc in global::System.Runtime.InteropServices.CollectionsMarshal.AsSpan(groups))
        {
            if (damaged && desc.health >= 1.0f)
            {
                continue;
            }
            Archetype.CollisionGroup? group = ship != null ? ship.get_group_by_id(desc.id) : null;
            if (group != null)
            {
                writer.write_string(key, $"{(string)group.obj}, {SaveNumber(desc.health)}");
            }
        }
    }
}
