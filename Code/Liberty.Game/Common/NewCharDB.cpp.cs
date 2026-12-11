using System.Collections.Generic;

namespace Liberty.Game.Common;
using static Liberty.Game.Common.NewCharDB_cpp;

public static partial class NewChar
{
    public partial class Database : NewChar.IDatabase
    {
        private SortedDictionary<uint, NewChar.Faction> factions = [];
        private Dictionary<uint, NewChar.Package> packages = [];
        private Dictionary<uint, NewChar.Pilot> pilots = [];
        private Dictionary<uint, NewChar.Base> bases = [];
    }
}

public static partial class NewChar
{
    public partial class Database
    {
        public override NewChar.Faction? find_faction(uint id)
        {
            return factions.GetValueOrDefault(id);
        }

        public override NewChar.Package? find_package(uint id)
        {
            return packages.GetValueOrDefault(id);
        }

        public override NewChar.Pilot? find_pilot(uint id)
        {
            return pilots.GetValueOrDefault(id);
        }

        public override NewChar.Base? find_base(uint id)
        {
            return bases.GetValueOrDefault(id);
        }

        public override void enumerate_factions(NewChar.FactionCB? callback, object? context)
        {
            foreach ((uint id, NewChar.Faction faction) in factions)
            {
                if (!callback(id, faction, context))
                {
                    break;
                }
            }
        }

        public override void clear()
        {
            factions.Clear();
            packages.Clear();
            pilots.Clear();
            bases.Clear();
        }

        public override void add_faction(NewChar.Faction faction)
        {
            factions.TryAdd(faction.id, faction);
        }

        public override void add_package(NewChar.Package package)
        {
            packages.TryAdd(package.id, package);
        }

        public override void add_pilot(NewChar.Pilot pilot)
        {
            pilots.TryAdd(pilot.id, pilot);
        }

        public override void add_base(NewChar.Base @base)
        {
            bases.TryAdd(@base.id, @base);
        }

        public override void load(string? file)
        {
            INI_Reader ini = new INI_Reader();
            if (!ini.open(file))
            {
                COMMON_ERROR("Common/NewCharDB.cpp", 175, $"failed to open configuration file ({file})\n");
                return;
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
                            faction.bases.Add(@base.id);
                        }
                        else if (ini.is_value("package"))
                        {
                            faction.packages.Add(CreateID(ini.get_value_string()));
                        }
                        else if (ini.is_value("pilot"))
                        {
                            faction.pilots.Add(CreateID(ini.get_value_string()));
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
                    }
                    add_pilot(pilot);
                }
            }
        }
    }
}

internal static partial class NewCharDB_cpp
{
    internal static NewChar.Database TheDatabase = new();

    internal static void ReadList(INI_Reader ini, List<string> list)
    {
        list.Clear();
        for (uint i = 0; !ini.is_value_empty(i); i++)
        {
            list.Add(ini.get_value_string(i)!);
        }
    }
}
