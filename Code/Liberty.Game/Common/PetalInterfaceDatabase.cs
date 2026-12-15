using System;
using System.Collections.Generic;

namespace Liberty.Game.Common;

public class PetalInterfaceDatabase
{
    public class PetalRecord
    {
        public uint Id;
        public string Name = "";
        public List<UniqueCacheString> Hardpoints = [];
    }

    public SortedDictionary<uint, PetalInterfaceDatabase.PetalRecord> GetRecords(PetalCategory category)
    {
        return _records[(int)category];
    }

    private SortedDictionary<uint, PetalInterfaceDatabase.PetalRecord>[] _records = Arrays.New(CategoryCount, () => new SortedDictionary<uint, PetalInterfaceDatabase.PetalRecord>());

    public PetalInterfaceDatabase()
    {
    }

    public void Destroy()
    {
        foreach (SortedDictionary<uint, PetalInterfaceDatabase.PetalRecord> category in _records)
        {
            category.Clear();
        }
    }

    public void LoadFromIni(string? file)
    {
        string path = "";
        GamePaths.GetFileSystemPath(ref path, file, global::Liberty.Files.FileSystems.DataFolder.Files);

        string nickname = "";
        string mesh = "";
        string[] hardpoints = Arrays.Text(MaxHardpoints);

        IniFileReader ini = new IniFileReader();
        if (!ini.Open(path))
        {
            GameLog.Error($"Cannot open petal database file {path}");
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("ObjectTable"))
            {
                continue;
            }
            while (ini.ReadValue())
            {
                string? name = ini.GetValueName();
                PetalCategory category = PetalCategory.None;
                if (string.Equals(name, "room", StringComparison.OrdinalIgnoreCase))
                {
                    category = PetalCategory.Room;
                }
                else if (string.Equals(name, "cart", StringComparison.OrdinalIgnoreCase))
                {
                    category = PetalCategory.EquipmentCart;
                }
                else if (string.Equals(name, "prop", StringComparison.OrdinalIgnoreCase))
                {
                    category = PetalCategory.Prop;
                }
                else
                {
                    GameLog.Error($"Invalid category '{name}' in petal database file {path}");
                }

                if (ini.IsValueEmpty(0) || ini.IsValueEmpty(1))
                {
                    GameLog.Error($"Invalid PetalDB entry {ini.GetValueString()} in .ini file {path}, cannot find nickname and mesh");
                }

                nickname = ini.GetValueString(0);
                mesh = ini.GetValueString(1);

                int count = 0;
                for (int index = 2; count < MaxHardpoints && !ini.IsValueEmpty((uint)index); index++)
                {
                    hardpoints[count++] = ini.GetValueString((uint)index);
                }
                if (category != PetalCategory.None)
                {
                    AddRecord(category, nickname, mesh, hardpoints, count);
                }
            }
        }
        ini.Close();
    }

    private static readonly string?[] s_categoryNames =
    [
        "Room", "Spaceship", "Solar", "Asteroid", "Equipment", "Equipment Cart", "Prop",
    ];

    public static PetalCategory GetCategory(string? name)
    {
        if (name == null || name.Length == 0)
        {
            return PetalCategory.None;
        }
        for (int category = 0; category < CategoryCount; category++)
        {
            if (string.Equals(name, s_categoryNames[category], StringComparison.Ordinal))
            {
                return (PetalCategory)category;
            }
        }
        GameLog.Warning($"Unknown Petal category name {name}");
        return PetalCategory.None;
    }

    private void AddRecord(PetalCategory category, string? nickname, string name, string[] hardpoints, int count)
    {
        PetalInterfaceDatabase.PetalRecord record = new PetalInterfaceDatabase.PetalRecord();
        record.Id = NicknameId.Create(nickname);
        record.Name = name;
        for (int hardpointIndex = 0; hardpointIndex < count; hardpointIndex++)
        {
            record.Hardpoints.Add(new UniqueCacheString(hardpoints[hardpointIndex]));
        }
        _records[(int)category].TryAdd(record.Id, record);
    }

    public PetalInterfaceDatabase.PetalRecord? FindRecord(PetalCategory category, uint id)
    {
        return _records[(int)category].GetValueOrDefault(id);
    }

    internal const int MaxHardpoints = 16;

    private const int CategoryCount = 7;
}
