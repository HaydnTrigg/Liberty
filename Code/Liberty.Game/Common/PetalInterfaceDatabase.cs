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

    public SortedDictionary<uint, PetalInterfaceDatabase.PetalRecord> GetRecords(int category)
    {
        return _records[category];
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
                int category = -1;
                if (string.Equals(name, "room", StringComparison.OrdinalIgnoreCase))
                {
                    category = RoomCategory;
                }
                else if (string.Equals(name, "cart", StringComparison.OrdinalIgnoreCase))
                {
                    category = CartCategory;
                }
                else if (string.Equals(name, "prop", StringComparison.OrdinalIgnoreCase))
                {
                    category = PropCategory;
                }
                else
                {
                    GameLog.Error($"Invalid category '{name}' in petal database file {path}");
                }

                if (ini.IsValueEmpty(0) || ini.IsValueEmpty(1))
                {
                    GameLog.Error($"Invalid PetalDB entry {ini.GetValueString()} in .ini file {path}, cannot find nickname and mesh");
                }

                nickname = ini.GetValueString(0)!;
                mesh = ini.GetValueString(1)!;

                int count = 0;
                for (int index = 2; count < MaxHardpoints && !ini.IsValueEmpty((uint)index); index++)
                {
                    hardpoints[count++] = ini.GetValueString((uint)index)!;
                }
                if (category != -1)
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

    public static int GetCategory(string? name)
    {
        if (name == null || name.Length == 0)
        {
            return -1;
        }
        for (int category = 0; category < CategoryCount; category++)
        {
            if (string.Equals(name, s_categoryNames[category], StringComparison.Ordinal))
            {
                return category;
            }
        }
        GameLog.Warning($"Unknown Petal category name {name}");
        return -1;
    }

    private void AddRecord(int category, string? nickname, string? name, string[] hardpoints, int count)
    {
        PetalInterfaceDatabase.PetalRecord record = new PetalInterfaceDatabase.PetalRecord();
        record.Id = NicknameId.Create(nickname);
        record.Name = name;
        for (int hardpointIndex = 0; hardpointIndex < count; hardpointIndex++)
        {
            record.Hardpoints.Add(new UniqueCacheString(hardpoints[hardpointIndex]));
        }
        _records[category].TryAdd(record.Id, record);
    }

    public PetalInterfaceDatabase.PetalRecord? FindRecord(int category, uint id)
    {
        return _records[category].GetValueOrDefault(id);
    }

    internal const int MaxHardpoints = 16;

    private const int CategoryCount = 7;

    private const int RoomCategory = 0;

    private const int CartCategory = 5;

    private const int PropCategory = 6;
}
