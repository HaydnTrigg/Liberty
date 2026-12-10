
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CharDescrip_cpp;

public partial class DetailSwitchTable
{
    public DetailSwitchTable()
    {
        fov = 20.0f;
        sizex = 1280.0f;
        table.reserve(16);
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public float get_switch_distance(float distance)
    {
        int count = table.size();
        if (count == 0)
        {
            return 1.0f;
        }
        if (distance >= table[0].first)
        {
            return table[0].second;
        }
        if (distance <= table[count - 1].first)
        {
            return table[count - 1].second;
        }
        for (int i = 0; i < count - 1; i++)
        {
            if (table[i].first >= distance && table[i + 1].first <= distance)
            {
                float x0 = table[i].first;
                float y0 = table[i].second;
                return y0 + (table[i + 1].second - y0) * (distance - x0) / (table[i + 1].first - x0);
            }
        }
        return 1.0f;
    }

    public float adjust_distance(float distance, float newFov, float newWidth)
    {
        const float DEGREES_TO_RADIANS = (float)(3.14159 / 180.0);
        float a = (float)global::System.Math.Tan(newFov * DEGREES_TO_RADIANS);
        float b = (float)global::System.Math.Tan(fov * DEGREES_TO_RADIANS);
        return distance * (a / b);
    }

    private void add_table_entry(float distance, float value)
    {
        table.push_back(new StdPair<float, float>(distance, value));
    }

    public void read_from_ini(INI_Reader? ini)
    {
        while (ini.read_value())
        {
            if (ini.is_value("switch"))
            {
                float distance = (float)ini.value_num(0);
                float value = (float)ini.value_num(1);
                add_table_entry(distance, value);
            }
            else if (ini.is_value("fovx"))
            {
                fov = (float)(ini.value_num(0) * 0.5);
            }
            else if (ini.is_value("sizex"))
            {
                sizex = (float)ini.value_num(0);
            }
        }
    }
}

public partial class bodypart
{
    public bodypart()
    {
        id = 0;
        gender = 0;
        switchTable = null;
        petalAnims = null;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void init(string? name, string? meshName, int partGender, StdList<string>? anims, DetailSwitchTable? table)
    {
        id = NameToID(name);
        mesh = meshName;
        gender = partGender;
        petalAnims = anims;
        switchTable = table;
    }

    public string? get_name()
    {
        NameText = CRuntime._ultoa(id, 10);
        return NameText;
    }
}

public partial class accessory
{
    public accessory()
    {
        id = 0;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void init(string? name, string? meshName, string? accessoryHardpointName, string? characterHardpointName, StdList<string> materialList)
    {
        id = NameToID(name);
        mesh = meshName;
        accessoryHardpoint = accessoryHardpointName;
        characterHardpoint = characterHardpointName;
        materials.CopyFrom(materialList);
    }

    public string? get_name()
    {
        NameText = CRuntime._ultoa(id, 10);
        return NameText;
    }
}

public partial class costume
{
    public costume()
    {
        id = 0;
        gender = 0;
        parts = new bodypart?[4];
        accessories = 0;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void set_part(int type, bodypart? part)
    {
        parts[type] = part;
        CostumeGenderAdjust(ref gender, part.get_gender());
    }
}

public partial class CostumeDescriptions
{
    public CostumeDescriptions()
    {
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public bodypart? find_bodypart(int type, uint id)
    {
        var it = bodyparts[type].find(id);
        return it != bodyparts[type].end() ? it.Value.second : null;
    }

    public bodypart? find_bodypart(int type, string? name)
    {
        return find_bodypart(type, NameToID(name));
    }

    public accessory? find_accessory(uint id)
    {
        var it = accessories.find(id);
        return it != accessories.end() ? it.Value.second : null;
    }

    public accessory? find_accessory(string? name)
    {
        return find_accessory(NameToID(name));
    }

    public costume? find_costume(uint id)
    {
        var it = costumes.find(id);
        return it != costumes.end() ? it.Value.second : null;
    }

    public costume? find_costume(string? name)
    {
        return find_costume(NameToID(name));
    }

    public void get_costume(string? name, ref Costume result)
    {
        get_costume((int)NameToID(name), ref result);
    }

    public void get_costume(int id, ref Costume result)
    {
        costume? found = find_costume((uint)id);
        if (found == null)
        {
            COMMON_ERROR("Common/CharDescrip.cpp", 314, "Costume id %x does not exist\n", id);
            result = new Costume();
            return;
        }

        result.head = found.head != null ? found.head.get_name_crc() : 0;
        result.body = found.body != null ? found.body.get_name_crc() : 0;
        result.leftHand = found.leftHand != null ? found.leftHand.get_name_crc() : 0;
        result.rightHand = found.rightHand != null ? found.rightHand.get_name_crc() : 0;
        result.accessories = found.accessories;
        for (int i = 0; i < result.accessories; i++)
        {
            result.accessory[i] = found.accessory[i].get_name_crc();
        }
    }

    public int get_costume_gender(in Costume c)
    {
        int gender = 0;
        global::System.Span<uint> parts = [c.body, c.head, c.leftHand, c.rightHand];
        for (int type = 0; type < 4; type++)
        {
            if (parts[type] == 0)
            {
                continue;
            }
            bodypart? part = find_bodypart(type, parts[type]);
            if (part == null)
            {
                continue;
            }
            if (!CostumeGenderAdjust(ref gender, part.get_gender()))
            {
                COMMON_ERROR("Common/CharDescrip.cpp", 350, "Costume body/head/lhand/rhand values %u/%u/%u/%u have inconsistent gender\n", c.body, c.head,
                    c.leftHand, c.rightHand);
            }
        }
        return gender;
    }

    private void warn(INI_Reader? arg0)
    {
    }

    private void load_bodypart(int type, int gender, DetailSwitchTable? table, INI_Reader? ini)
    {
        string nickname = "";
        string mesh = "";
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname = ini.get_value_string();
            }
            else if (ini.is_value("mesh"))
            {
                mesh = ini.get_value_string();
            }
            else if (ini.is_value("multilevel"))
            {
                COMMON_WARNING("Common/CharDescrip.cpp", 376, "%s", "multilevel is obsolete");
            }
            else
            {
                warn(ini);
            }
        }

        if (nickname.Length == 0 || mesh.Length == 0)
        {
            return;
        }

        StdList<string>? anims = !petalAnims.empty() ? petalAnims.back() : null;

        bodypart part = new bodypart();
        part.init(nickname, mesh, gender, anims, table);
        bodyparts[type].insert(new StdPair<uint, bodypart>(part.id, part));
    }

    private void load_accessory(INI_Reader? ini)
    {
        string nickname = "";
        string mesh = "";
        string hardpoint = "";
        string bodyHardpoint = "";
        StdList<string> materials = new();
        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname = ini.get_value_string();
            }
            else if (ini.is_value("mesh"))
            {
                mesh = ini.get_value_string();
            }
            else if (ini.is_value("hardpoint"))
            {
                hardpoint = ini.get_value_string();
            }
            else if (ini.is_value("body_hardpoint"))
            {
                bodyHardpoint = ini.get_value_string();
            }
            else if (ini.is_value("material_library"))
            {
                materials.push_back(ini.get_value_string());
            }
            else
            {
                warn(ini);
            }
        }

        accessory item = new accessory();
        item.init(nickname, mesh, hardpoint, bodyHardpoint, materials);
        accessories.insert(new StdPair<uint, accessory>(item.id, item));
    }

    public void load_bodyparts(string? file)
    {
        using INI_Reader ini = new INI_Reader();
        if (!ini.open(file, false))
        {
            COMMON_ERROR("Common/CharDescrip.cpp", 446, "Cannot open bodyparts ini file: %s", file);
            return;
        }

        DetailSwitchTable? table = null;
        int gender = 0;
        while (ini.read_header())
        {
            if (ini.is_header("Skeleton"))
            {
                gender = 0;
                while (ini.read_value())
                {
                    if (ini.is_value("nomotion"))
                    {
                        COMMON_WARNING("Common/CharDescrip.cpp", 461, "%s", "nomotion is obsolete");
                    }
                    else if (ini.is_value("sex"))
                    {
                        string? sex = ini.get_value_string();
                        if (CRuntime.StrICmp(sex, "none") == 0)
                        {
                            gender = 0;
                        }
                        else if (CRuntime.StrICmp(sex, "male") == 0)
                        {
                            gender = 1;
                        }
                        else if (CRuntime.StrICmp(sex, "female") == 0)
                        {
                            gender = 2;
                        }
                        else
                        {
                            warn(ini);
                        }
                    }
                    else
                    {
                        warn(ini);
                    }
                }
            }
            else if (ini.is_header("Animations"))
            {
                while (ini.read_value())
                {
                    if (ini.is_value("anim"))
                    {
                        AddName(animations, ini.get_value_string());
                    }
                    else if (ini.is_value("preload"))
                    {
                        AddName(preloads, ini.get_value_string());
                    }
                    else
                    {
                        warn(ini);
                    }
                }
            }
            else if (ini.is_header("PetalAnimations"))
            {
                StdList<string> anims = new();
                while (ini.read_value())
                {
                    if (ini.is_value("anim"))
                    {
                        AddName(anims, ini.get_value_string());
                    }
                    else
                    {
                        warn(ini);
                    }
                }
                petalAnims.push_back(anims);
            }
            else if (ini.is_header("DetailSwitchTable"))
            {
                DetailSwitchTable switchTable = new DetailSwitchTable();
                switchTable.read_from_ini(ini);
                switchTables.push_back(switchTable);
                table = switchTables.back();
            }
            else if (ini.is_header("Accessory"))
            {
                load_accessory(ini);
            }
            else
            {
                int type = GetPartType(ini.get_header_ptr());
                if (type != -1)
                {
                    load_bodypart(type, gender, table, ini);
                }
                else
                {
                    COMMON_ERROR("Common/CharDescrip.cpp", 539, "Unknown header %s in bodyparts.ini\n", ini.get_header_ptr());
                }
            }
        }
        ini.close();
    }

    public void load_costumes(string? file)
    {
        using INI_Reader ini = new INI_Reader();
        if (!ini.open(file, false))
        {
            COMMON_ERROR("Common/CharDescrip.cpp", 557, "Cannot open costume ini file: %s", file);
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("Costume"))
            {
                COMMON_WARNING("Common/CharDescrip.cpp", 565, "Unknown header %s in costumes.ini\n", ini.get_header_ptr());
                continue;
            }

            costume c = new costume();
            string nickname = "";
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    string? name = ini.get_value_string();
                    nickname = Text.Fit(name, 1024 - 1);
                    c.id = NameToID(name);
                }
                else if (ini.is_value("accessory"))
                {
                    string? name = ini.get_value_string();
                    accessory? found = find_accessory(name);
                    if (found == null)
                    {
                        COMMON_WARNING("Common/CharDescrip.cpp", 581, "Cannot find accessory %s for costume %s\n", name, nickname);
                    }
                    else if (c.accessories >= 8)
                    {
                        COMMON_WARNING("Common/CharDescrip.cpp", 585, "Too many accessories for costume %s, %s ignored\n", nickname, name);
                    }
                    else
                    {
                        c.accessory[c.accessories++] = found;
                    }
                }
                else
                {
                    string? typeName = ini.get_name_ptr();
                    int type = GetPartType(typeName);
                    if (type == -1)
                    {
                        COMMON_WARNING("Common/CharDescrip.cpp", 598, "Invalid part type %s for costume %s\n", typeName, nickname);
                        continue;
                    }

                    string? name = ini.get_value_string();
                    bodypart? found = find_bodypart(type, name);
                    if (found != null)
                    {
                        c.set_part(type, found);
                    }
                    else
                    {
                        COMMON_WARNING("Common/CharDescrip.cpp", 610, "Cannot find bodypart %s (type %s) for costume %s\n", name, typeName, nickname);
                    }
                }
            }
            costumes.insert(new StdPair<uint, costume>(c.id, c));
        }
        ini.close();
    }
}

public static partial class Globals
{
    public static bool CostumeGenderAdjust(ref int gender, int partGender)
    {
        if (partGender == 0)
        {
            return true;
        }
        if (gender == 0)
        {
            gender = partGender;
            return true;
        }
        return gender == partGender;
    }

    public static bool Costume_is_equal(in Costume a, in Costume b)
    {
        if (a.accessories != b.accessories)
        {
            return false;
        }
        bool equal = a.head == b.head && a.body == b.body && a.leftHand == b.leftHand && a.rightHand == b.rightHand;
        for (int i = 0; i < a.accessories; i++)
        {
            if (a.accessory[i] != b.accessory[i])
            {
                equal = false;
            }
        }
        return equal;
    }

    public static void LoadBodypartDescriptions(string? file_name)
    {
        if (Descriptions == null)
        {
            Descriptions = new CostumeDescriptions();
        }
        Descriptions.load_bodyparts(file_name);
    }

    public static void LoadCostumeDescriptions(string? file_name)
    {
        if (Descriptions == null)
        {
            Descriptions = new CostumeDescriptions();
        }
        Descriptions.load_costumes(file_name);
    }

    public static void FreeCostumeDescriptions()
    {
        Descriptions?.Delete();
        Descriptions = null;
    }

    public static CostumeDescriptions? GetCostumeDescriptions()
    {
        return Descriptions;
    }
}

internal static partial class CharDescrip_cpp
{
    internal static CostumeDescriptions? Descriptions;
    internal static string NameText { get; set => field = Text.Fit(value, 255); } = "";
    internal static readonly string?[] PART_TYPE_NAMES = ["Body", "Head", "LeftHand", "RightHand"];

    internal static uint NameToID(string? name)
    {
        uint id = (uint)CRuntime.LegacyAtoi(name);
        if (id != 0)
        {
            return id;
        }
        return CreateID(name);
    }

    internal static int GetPartType(string? name)
    {
        for (int type = 0; type < 4; type++)
        {
            if (CRuntime.StrICmp(PART_TYPE_NAMES[type], name) == 0)
            {
                return type;
            }
        }
        return -1;
    }

    internal static void AddName(StdList<string> names, string? name)
    {
        foreach (string known in names)
        {
            if (CRuntime.StrICmp(name, known) == 0)
            {
                return;
            }
        }
        names.push_back(name);
    }
}
