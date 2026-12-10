
namespace Liberty.Game.Common;
using static Liberty.Game.Common.NewCharDB_cpp;

public static partial class NewChar
{
    public partial class Database : NewChar.IDatabase
    {
        private StdMap<uint, NewChar.Faction> factions = new(() => new NewChar.Faction());
        private StdMap<uint, NewChar.Package> packages = new(() => new NewChar.Package());
        private StdMap<uint, NewChar.Pilot> pilots = new(() => new NewChar.Pilot());
        private StdMap<uint, NewChar.Base> bases = new(() => new NewChar.Base());
    }
}

public static partial class NewChar
{
    public partial class Database
    {
        public override NewChar.Faction? find_faction(uint id)
        {
            return Find(factions, id);
        }

        public override NewChar.Package? find_package(uint id)
        {
            return Find(packages, id);
        }

        public override NewChar.Pilot? find_pilot(uint id)
        {
            return Find(pilots, id);
        }

        public override NewChar.Base? find_base(uint id)
        {
            return Find(bases, id);
        }

        public override void enumerate_factions(NewChar.FactionCB? callback, object? context)
        {
            foreach (var entry in factions)
            {
                if (!callback(entry.first, entry.second, context))
                {
                    break;
                }
            }
        }

        public override void clear()
        {
            factions.clear();
            packages.clear();
            pilots.clear();
            bases.clear();
        }

        public override bool add_faction(NewChar.Faction faction)
        {
            return Add(factions, faction);
        }

        public override bool add_package(NewChar.Package package)
        {
            return Add(packages, package);
        }

        public override bool add_pilot(NewChar.Pilot pilot)
        {
            return Add(pilots, pilot);
        }

        public override bool add_base(NewChar.Base @base)
        {
            return Add(bases, @base);
        }

        public override bool remove_faction(uint id)
        {
            return Remove(factions, id);
        }

        public override bool remove_package(uint id)
        {
            return Remove(packages, id);
        }

        public override bool remove_pilot(uint id)
        {
            return Remove(pilots, id);
        }

        public override bool remove_base(uint id)
        {
            return Remove(bases, id);
        }

        public override bool load(string? file)
        {
            using INI_Reader ini = new INI_Reader();
            if (!ini.open(file, false))
            {
                COMMON_ERROR("Common/NewCharDB.cpp", 175, "failed to open configuration file (%s)\n", file);
                return false;
            }

            while (ini.read_header())
            {
                if (ini.is_header("Faction"))
                {
                    NewChar.Faction faction = new NewChar.Faction();
                    while (ini.read_value())
                    {
                        if (ini.is_value("nickname"))
                        {
                            faction.id = CreateID(ini.get_value_string());
                        }
                        else if (ini.is_value("rep_group"))
                        {
                            faction.nickname = ini.get_value_string();
                        }
                        else if (ini.is_value("base"))
                        {
                            NewChar.Base @base = new NewChar.Base();
                            @base.id = CreateID(ini.get_value_string());
                            @base.nickname = ini.get_value_string();
                            add_base(@base);
                            faction.bases.insert(@base.id);
                        }
                        else if (ini.is_value("package"))
                        {
                            faction.packages.insert(CreateID(ini.get_value_string()));
                        }
                        else if (ini.is_value("pilot"))
                        {
                            faction.pilots.insert(CreateID(ini.get_value_string()));
                        }
                    }
                    add_faction(faction);
                }
                else if (ini.is_header("Package"))
                {
                    NewChar.Package package = new NewChar.Package();
                    while (ini.read_value())
                    {
                        if (ini.is_value("nickname"))
                        {
                            package.id = CreateID(ini.get_value_string());
                        }
                        else if (ini.is_value("strid_name"))
                        {
                            package.stridName = DoubleToInt(ini.value_num(0));
                        }
                        else if (ini.is_value("strid_desc"))
                        {
                            package.stridDesc = DoubleToInt(ini.value_num(0));
                        }
                        else if (ini.is_value("ship"))
                        {
                            package.ship = ini.get_value_string();
                        }
                        else if (ini.is_value("loadout"))
                        {
                            package.loadout = ini.get_value_string();
                        }
                        else if (ini.is_value("money"))
                        {
                            package.money = DoubleToInt(ini.value_num(0));
                        }
                    }
                    add_package(package);
                }
                else if (ini.is_header("Pilot"))
                {
                    NewChar.Pilot pilot = new NewChar.Pilot();
                    while (ini.read_value())
                    {
                        if (ini.is_value("nickname"))
                        {
                            pilot.id = CreateID(ini.get_value_string());
                        }
                        else if (ini.is_value("body"))
                        {
                            pilot.baseCostume = ini.get_value_string();
                        }
                        else if (ini.is_value("body.anim"))
                        {
                            ReadList(ini, pilot.bodyAnims);
                        }
                        else if (ini.is_value("comm"))
                        {
                            pilot.commCostume = ini.get_value_string();
                        }
                        else if (ini.is_value("comm.anim"))
                        {
                            ReadList(ini, pilot.commAnims);
                        }
                        else if (ini.is_value("voice"))
                        {
                            pilot.voice = ini.get_value_string();
                        }
                        else if (ini.is_value("thumb"))
                        {
                            pilot.thumb = ini.get_value_string();
                        }
                    }
                    add_pilot(pilot);
                }
            }
            return true;
        }

        public override bool save(string? arg0)
        {
            return false;
        }
    }
}

internal static partial class NewCharDB_cpp
{
    internal static NewChar.Database TheDatabase = new();

    internal static NewChar.Base? Find(StdMap<uint, NewChar.Base> records, uint id)
    {
        var it = records.find(id);
        return it != records.end() ? it.Value.second : null;
    }

    internal static NewChar.Faction? Find(StdMap<uint, NewChar.Faction> records, uint id)
    {
        var it = records.find(id);
        return it != records.end() ? it.Value.second : null;
    }

    internal static NewChar.Package? Find(StdMap<uint, NewChar.Package> records, uint id)
    {
        var it = records.find(id);
        return it != records.end() ? it.Value.second : null;
    }

    internal static NewChar.Pilot? Find(StdMap<uint, NewChar.Pilot> records, uint id)
    {
        var it = records.find(id);
        return it != records.end() ? it.Value.second : null;
    }

    internal static bool Add(StdMap<uint, NewChar.Base> records, NewChar.Base record)
    {
        return records.emplace(record.id, record).second;
    }

    internal static bool Add(StdMap<uint, NewChar.Faction> records, NewChar.Faction record)
    {
        return records.emplace(record.id, record).second;
    }

    internal static bool Add(StdMap<uint, NewChar.Package> records, NewChar.Package record)
    {
        return records.emplace(record.id, record).second;
    }

    internal static bool Add(StdMap<uint, NewChar.Pilot> records, NewChar.Pilot record)
    {
        return records.emplace(record.id, record).second;
    }

    internal static bool Remove(StdMap<uint, NewChar.Base> records, uint id)
    {
        return records.erase(id) != 0;
    }

    internal static bool Remove(StdMap<uint, NewChar.Faction> records, uint id)
    {
        return records.erase(id) != 0;
    }

    internal static bool Remove(StdMap<uint, NewChar.Package> records, uint id)
    {
        return records.erase(id) != 0;
    }

    internal static bool Remove(StdMap<uint, NewChar.Pilot> records, uint id)
    {
        return records.erase(id) != 0;
    }

    internal static void ReadList(INI_Reader ini, StdVector<string> list)
    {
        list.clear();
        for (uint i = 0; !ini.is_value_empty(i); i++)
        {
            list.push_back(ini.get_value_string(i));
        }
    }
}
