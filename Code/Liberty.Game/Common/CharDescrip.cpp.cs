using System.Collections.Generic;
using System.Globalization;
using System;

namespace Liberty.Game.Common;
using static Liberty.Game.Common.CharDescrip_cpp;

public partial class DetailSwitchTable
{
    public DetailSwitchTable()
    {
        fov = 20.0f;
        table.EnsureCapacity(16);
    }

    public float get_switch_distance(float distance)
    {
        int count = table.Count;
        if (count == 0)
        {
            return 1.0f;
        }
        if (distance >= table[0].distance)
        {
            return table[0].value;
        }
        if (distance <= table[count - 1].distance)
        {
            return table[count - 1].value;
        }
        for (int i = 0; i < count - 1; i++)
        {
            if (table[i].distance >= distance && table[i + 1].distance <= distance)
            {
                float x0 = table[i].distance;
                float y0 = table[i].value;
                return y0 + (table[i + 1].value - y0) * (distance - x0) / (table[i + 1].distance - x0);
            }
        }
        return 1.0f;
    }

    public float adjust_distance(float distance, float newFov)
    {
        const float DEGREES_TO_RADIANS = (float)(3.14159 / 180.0);
        float a = (float)global::System.Math.Tan(newFov * DEGREES_TO_RADIANS);
        float b = (float)global::System.Math.Tan(fov * DEGREES_TO_RADIANS);
        return distance * (a / b);
    }

    private void add_table_entry(float distance, float value)
    {
        table.Add((distance, value));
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
    }

    public void init(string? name, string? meshName, int partGender, DetailSwitchTable? table)
    {
        id = NameToID(name);
        mesh = meshName;
        gender = partGender;
        switchTable = table;
    }

    public string get_name()
    {
        return id.ToString(CultureInfo.InvariantCulture);
    }
}

public partial class accessory
{
    public accessory()
    {
        id = 0;
    }

    public void init(string? name, string? meshName, string? accessoryHardpointName, string? characterHardpointName, List<string> materialList)
    {
        id = NameToID(name);
        mesh = meshName;
        accessoryHardpoint = accessoryHardpointName;
        characterHardpoint = characterHardpointName;
        materials = [.. materialList];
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
        return bodyparts[type].GetValueOrDefault(id);
    }

    public bodypart? find_bodypart(int type, string? name)
    {
        return find_bodypart(type, NameToID(name));
    }

    public accessory? find_accessory(uint id)
    {
        return accessories.GetValueOrDefault(id);
    }

    public accessory? find_accessory(string? name)
    {
        return find_accessory(NameToID(name));
    }

    public costume? find_costume(uint id)
    {
        return costumes.GetValueOrDefault(id);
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
            COMMON_ERROR("Common/CharDescrip.cpp", 314, $"Costume id {id:x} does not exist\n");
            result = new Costume();
            return;
        }

        result.head = found.head != null ? found.head.get_name_crc() : 0;
        result.body = found.body != null ? found.body.get_name_crc() : 0;
        result.leftHand = found.leftHand != null ? found.leftHand.get_name_crc() : 0;
        result.rightHand = found.rightHand != null ? found.rightHand.get_name_crc() : 0;
        uint[] accessories = new uint[found.accessories];
        for (int i = 0; i < accessories.Length; i++)
        {
            accessories[i] = found.accessory[i].get_name_crc();
        }
        result.set_accessories(accessories);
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
                COMMON_ERROR("Common/CharDescrip.cpp", 350, $"Costume body/head/lhand/rhand values {c.body}/{c.head}/{c.leftHand}/{c.rightHand} have inconsistent gender\n");
            }
        }
        return gender;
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
                COMMON_WARNING("Common/CharDescrip.cpp", 376, "multilevel is obsolete");
            }
        }

        if (nickname.Length == 0 || mesh.Length == 0)
        {
            return;
        }

        bodypart part = new bodypart();
        part.init(nickname, mesh, gender, table);
        bodyparts[type].TryAdd(part.id, part);
    }

    private void load_accessory(INI_Reader? ini)
    {
        string nickname = "";
        string mesh = "";
        string hardpoint = "";
        string bodyHardpoint = "";
        List<string> materials = [];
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
                materials.Add(ini.get_value_string()!);
            }
        }

        accessory item = new accessory();
        item.init(nickname, mesh, hardpoint, bodyHardpoint, materials);
        accessories.TryAdd(item.id, item);
    }

    public void load_bodyparts(string? file)
    {
        INI_Reader ini = new INI_Reader();
        if (!ini.open(file))
        {
            COMMON_ERROR("Common/CharDescrip.cpp", 446, $"Cannot open bodyparts ini file: {file}");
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
                        COMMON_WARNING("Common/CharDescrip.cpp", 461, "nomotion is obsolete");
                    }
                    else if (ini.is_value("sex"))
                    {
                        string? sex = ini.get_value_string();
                        if (string.Equals(sex, "none", StringComparison.OrdinalIgnoreCase))
                        {
                            gender = 0;
                        }
                        else if (string.Equals(sex, "male", StringComparison.OrdinalIgnoreCase))
                        {
                            gender = 1;
                        }
                        else if (string.Equals(sex, "female", StringComparison.OrdinalIgnoreCase))
                        {
                            gender = 2;
                        }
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
                }
            }
            else if (ini.is_header("PetalAnimations"))
            {
            }
            else if (ini.is_header("DetailSwitchTable"))
            {
                DetailSwitchTable switchTable = new DetailSwitchTable();
                switchTable.read_from_ini(ini);
                switchTables.Add(switchTable);
                table = switchTable;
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
                    COMMON_ERROR("Common/CharDescrip.cpp", 539, $"Unknown header {ini.get_header_ptr()} in bodyparts.ini\n");
                }
            }
        }
        ini.close();
    }

    public void load_costumes(string? file)
    {
        INI_Reader ini = new INI_Reader();
        if (!ini.open(file))
        {
            COMMON_ERROR("Common/CharDescrip.cpp", 557, $"Cannot open costume ini file: {file}");
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("Costume"))
            {
                COMMON_WARNING("Common/CharDescrip.cpp", 565, $"Unknown header {ini.get_header_ptr()} in costumes.ini\n");
                continue;
            }

            costume c = new costume();
            string nickname = "";
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    string? name = ini.get_value_string();
                    nickname = name!;
                    c.id = NameToID(name);
                }
                else if (ini.is_value("accessory"))
                {
                    string? name = ini.get_value_string();
                    accessory? found = find_accessory(name);
                    if (found == null)
                    {
                        COMMON_WARNING("Common/CharDescrip.cpp", 581, $"Cannot find accessory {name} for costume {nickname}\n");
                    }
                    else if (c.accessories >= 8)
                    {
                        COMMON_WARNING("Common/CharDescrip.cpp", 585, $"Too many accessories for costume {nickname}, {name} ignored\n");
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
                        COMMON_WARNING("Common/CharDescrip.cpp", 598, $"Invalid part type {typeName} for costume {nickname}\n");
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
                        COMMON_WARNING("Common/CharDescrip.cpp", 610, $"Cannot find bodypart {name} (type {typeName}) for costume {nickname}\n");
                    }
                }
            }
            costumes.TryAdd(c.id, c);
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
    internal static readonly string?[] PART_TYPE_NAMES = ["Body", "Head", "LeftHand", "RightHand"];

    internal static uint NameToID(string? name)
    {
        uint id = (uint)LeadingNumber.WrappingInteger(name);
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
            if (string.Equals(PART_TYPE_NAMES[type], name, StringComparison.OrdinalIgnoreCase))
            {
                return type;
            }
        }
        return -1;
    }

    internal static void AddName(List<string> names, string? name)
    {
        foreach (string known in names)
        {
            if (string.Equals(name, known, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }
        names.Add(name!);
    }
}
