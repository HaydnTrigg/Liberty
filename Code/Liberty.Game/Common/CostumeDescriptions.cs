using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public class CostumeDescriptions
{
    public uint FindCostumeId(string? name)
    {
        uint id = 0;
        CostumeDescription? found = FindCostume(name);
        if (found != null)
        {
            id = found.Id;
        }
        return id;
    }

    public string? GetPartMesh(int type, uint id)
    {
        string? mesh = null;
        Bodypart? found = FindBodypart(type, id);
        if (found != null)
        {
            mesh = found.GetMesh();
        }
        return mesh;
    }

    public List<string> Animations = [];
    public List<string> Preloads = [];
    public List<DetailSwitchTable> SwitchTables = [];
    public SortedDictionary<uint, Bodypart>[] Bodyparts = [[], [], [], []];
    public SortedDictionary<uint, AccessoryDescription> Accessories = [];
    public SortedDictionary<uint, CostumeDescription> Costumes = [];

    public CostumeDescriptions()
    {
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public Bodypart? FindBodypart(int type, uint id)
    {
        return Bodyparts[type].GetValueOrDefault(id);
    }

    public Bodypart? FindBodypart(int type, string? name)
    {
        return FindBodypart(type, NameToId(name));
    }

    public AccessoryDescription? FindAccessory(uint id)
    {
        return Accessories.GetValueOrDefault(id);
    }

    public AccessoryDescription? FindAccessory(string? name)
    {
        return FindAccessory(NameToId(name));
    }

    public CostumeDescription? FindCostume(uint id)
    {
        return Costumes.GetValueOrDefault(id);
    }

    public CostumeDescription? FindCostume(string? name)
    {
        return FindCostume(NameToId(name));
    }

    public void GetCostume(string? name, ref Costume result)
    {
        GetCostume((int)NameToId(name), ref result);
    }

    public void GetCostume(int id, ref Costume result)
    {
        CostumeDescription? found = FindCostume((uint)id);
        if (found == null)
        {
            GameLog.Error($"Costume id {id:x} does not exist");
            result = new Costume();
            return;
        }

        result.Head = found.Head != null ? found.Head.GetNameCrc() : 0;
        result.Body = found.Body != null ? found.Body.GetNameCrc() : 0;
        result.LeftHand = found.LeftHand != null ? found.LeftHand.GetNameCrc() : 0;
        result.RightHand = found.RightHand != null ? found.RightHand.GetNameCrc() : 0;
        uint[] accessories = new uint[found.AccessoryCount];
        for (int accessoryIndex = 0; accessoryIndex < accessories.Length; accessoryIndex++)
        {
            accessories[accessoryIndex] = found.Accessories[accessoryIndex].GetNameCrc();
        }
        result.SetAccessories(accessories);
    }

    public int GetCostumeGender(in Costume costume)
    {
        int gender = 0;
        global::System.Span<uint> parts = [costume.Body, costume.Head, costume.LeftHand, costume.RightHand];
        for (int type = 0; type < 4; type++)
        {
            if (parts[type] == 0)
            {
                continue;
            }
            Bodypart? part = FindBodypart(type, parts[type]);
            if (part == null)
            {
                continue;
            }
            if (!AdjustGender(ref gender, part.GetGender()))
            {
                GameLog.Error($"Costume body/head/lhand/rhand values {costume.Body}/{costume.Head}/{costume.LeftHand}/{costume.RightHand} have inconsistent gender");
            }
        }
        return gender;
    }

    private void LoadBodypart(int type, int gender, DetailSwitchTable? table, IniFileReader? ini)
    {
        string nickname = "";
        string mesh = "";
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname = ini.GetValueString();
            }
            else if (ini.IsValue("mesh"))
            {
                mesh = ini.GetValueString();
            }
            else if (ini.IsValue("multilevel"))
            {
                GameLog.Warning("multilevel is obsolete");
            }
        }

        if (nickname.Length == 0 || mesh.Length == 0)
        {
            return;
        }

        Bodypart part = new Bodypart();
        part.Initialize(nickname, mesh, gender, table);
        Bodyparts[type].TryAdd(part.Id, part);
    }

    private void LoadAccessory(IniFileReader? ini)
    {
        string nickname = "";
        string mesh = "";
        string hardpoint = "";
        string bodyHardpoint = "";
        List<string> materials = [];
        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname = ini.GetValueString();
            }
            else if (ini.IsValue("mesh"))
            {
                mesh = ini.GetValueString();
            }
            else if (ini.IsValue("hardpoint"))
            {
                hardpoint = ini.GetValueString();
            }
            else if (ini.IsValue("body_hardpoint"))
            {
                bodyHardpoint = ini.GetValueString();
            }
            else if (ini.IsValue("material_library"))
            {
                materials.Add(ini.GetValueString()!);
            }
        }

        AccessoryDescription item = new AccessoryDescription();
        item.Initialize(nickname, mesh, hardpoint, bodyHardpoint, materials);
        Accessories.TryAdd(item.Id, item);
    }

    public void LoadBodyparts(string? file)
    {
        IniFileReader ini = new IniFileReader();
        if (!ini.Open(file))
        {
            GameLog.Error($"Cannot open bodyparts ini file: {file}");
            return;
        }

        DetailSwitchTable? table = null;
        int gender = 0;
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Skeleton"))
            {
                gender = 0;
                while (ini.ReadValue())
                {
                    if (ini.IsValue("nomotion"))
                    {
                        GameLog.Warning("nomotion is obsolete");
                    }
                    else if (ini.IsValue("sex"))
                    {
                        string? sex = ini.GetValueString();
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
            else if (ini.IsHeader("Animations"))
            {
                while (ini.ReadValue())
                {
                    if (ini.IsValue("anim"))
                    {
                        AddName(Animations, ini.GetValueString());
                    }
                    else if (ini.IsValue("preload"))
                    {
                        AddName(Preloads, ini.GetValueString());
                    }
                }
            }
            else if (ini.IsHeader("PetalAnimations"))
            {
            }
            else if (ini.IsHeader("DetailSwitchTable"))
            {
                DetailSwitchTable switchTable = new DetailSwitchTable();
                switchTable.ReadFromIni(ini);
                SwitchTables.Add(switchTable);
                table = switchTable;
            }
            else if (ini.IsHeader("Accessory"))
            {
                LoadAccessory(ini);
            }
            else
            {
                int type = GetPartType(ini.GetHeader());
                if (type != -1)
                {
                    LoadBodypart(type, gender, table, ini);
                }
                else
                {
                    GameLog.Error($"Unknown header {ini.GetHeader()} in bodyparts.ini");
                }
            }
        }
        ini.Close();
    }

    public void LoadCostumes(string? file)
    {
        IniFileReader ini = new IniFileReader();
        if (!ini.Open(file))
        {
            GameLog.Error($"Cannot open costume ini file: {file}");
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("Costume"))
            {
                GameLog.Warning($"Unknown header {ini.GetHeader()} in costumes.ini");
                continue;
            }

            CostumeDescription description = new CostumeDescription();
            string nickname = "";
            while (ini.ReadValue())
            {
                if (ini.IsValue("nickname"))
                {
                    string? name = ini.GetValueString();
                    nickname = name!;
                    description.Id = NameToId(name);
                }
                else if (ini.IsValue("accessory"))
                {
                    string? name = ini.GetValueString();
                    AccessoryDescription? found = FindAccessory(name);
                    if (found == null)
                    {
                        GameLog.Warning($"Cannot find accessory {name} for costume {nickname}");
                    }
                    else if (description.AccessoryCount >= 8)
                    {
                        GameLog.Warning($"Too many accessories for costume {nickname}, {name} ignored");
                    }
                    else
                    {
                        description.Accessories[description.AccessoryCount++] = found;
                    }
                }
                else
                {
                    string? typeName = ini.GetValueName();
                    int type = GetPartType(typeName);
                    if (type == -1)
                    {
                        GameLog.Warning($"Invalid part type {typeName} for costume {nickname}");
                        continue;
                    }

                    string? name = ini.GetValueString();
                    Bodypart? found = FindBodypart(type, name);
                    if (found != null)
                    {
                        description.SetPart(type, found);
                    }
                    else
                    {
                        GameLog.Warning($"Cannot find bodypart {name} (type {typeName}) for costume {nickname}");
                    }
                }
            }
            Costumes.TryAdd(description.Id, description);
        }
        ini.Close();
    }

    public static bool AdjustGender(ref int gender, int partGender)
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

    public static void LoadBodypartFile(string? fileName)
    {
        if (s_descriptions == null)
        {
            s_descriptions = new CostumeDescriptions();
        }
        s_descriptions.LoadBodyparts(fileName);
    }

    public static void LoadCostumeFile(string? fileName)
    {
        if (s_descriptions == null)
        {
            s_descriptions = new CostumeDescriptions();
        }
        s_descriptions.LoadCostumes(fileName);
    }

    public static void Free()
    {
        s_descriptions?.Delete();
        s_descriptions = null;
    }

    public static CostumeDescriptions? Get()
    {
        return s_descriptions;
    }

    internal static CostumeDescriptions? s_descriptions;

    internal static readonly string?[] s_partTypeNames = ["Body", "Head", "LeftHand", "RightHand"];

    internal static uint NameToId(string? name)
    {
        uint id = (uint)LeadingNumber.WrappingInteger(name);
        if (id != 0)
        {
            return id;
        }
        return NicknameId.Create(name);
    }

    internal static int GetPartType(string? name)
    {
        for (int type = 0; type < 4; type++)
        {
            if (string.Equals(CostumeDescriptions.s_partTypeNames[type], name, StringComparison.OrdinalIgnoreCase))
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
