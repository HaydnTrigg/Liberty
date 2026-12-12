using System.Collections.Generic;

namespace Liberty.Game.Common;

public static class NewCharacterOptions
{
    public class Faction
    {
        public uint Id;
        public string ReputationGroup = "";
        public SortedSet<uint> Bases = [];
        public SortedSet<uint> Packages = [];
        public SortedSet<uint> Pilots = [];
    }

    public class Package
    {
        public uint Id;
        public int DescriptionStringId;
        public string Ship = "";
        public string Loadout = "";
        public int Money;
    }

    public class Pilot
    {
        public uint Id;
        public string BaseCostume = "";
        public List<string> BodyAnims = [];
        public string CommCostume = "";
        public List<string> CommAnims = [];
        public string Voice = "";
    }

    public class Base
    {
        public uint Id;
        public string Nickname = "";
    }

    public delegate bool FactionCallback(uint id, NewCharacterOptions.Faction? faction, object? context);

    public interface IDatabase
    {
        NewCharacterOptions.Faction? FindFaction(uint id);

        NewCharacterOptions.Package? FindPackage(uint id);

        NewCharacterOptions.Pilot? FindPilot(uint id);

        NewCharacterOptions.Base? FindBase(uint id);

        void EnumerateFactions(NewCharacterOptions.FactionCallback? callback, object? context);

        void Clear();

        void AddFaction(NewCharacterOptions.Faction faction);

        void AddPackage(NewCharacterOptions.Package package);

        void AddPilot(NewCharacterOptions.Pilot pilot);

        void AddBase(NewCharacterOptions.Base @base);

        void Load(string? file);
    }
    public static NewCharacterOptions.IDatabase? TheDatabase = Database.s_instance;

    public class Database : NewCharacterOptions.IDatabase
    {
        private SortedDictionary<uint, NewCharacterOptions.Faction> _factions = [];
        private Dictionary<uint, NewCharacterOptions.Package> _packages = [];
        private Dictionary<uint, NewCharacterOptions.Pilot> _pilots = [];
        private Dictionary<uint, NewCharacterOptions.Base> _bases = [];

        internal static NewCharacterOptions.Database s_instance = new();

        internal static void ReadList(IniFileReader ini, List<string> list)
        {
            list.Clear();
            for (uint valueIndex = 0; !ini.IsValueEmpty(valueIndex); valueIndex++)
            {
                list.Add(ini.GetValueString(valueIndex)!);
            }
        }

        public NewCharacterOptions.Faction? FindFaction(uint id)
        {
            return _factions.GetValueOrDefault(id);
        }

        public NewCharacterOptions.Package? FindPackage(uint id)
        {
            return _packages.GetValueOrDefault(id);
        }

        public NewCharacterOptions.Pilot? FindPilot(uint id)
        {
            return _pilots.GetValueOrDefault(id);
        }

        public NewCharacterOptions.Base? FindBase(uint id)
        {
            return _bases.GetValueOrDefault(id);
        }

        public void EnumerateFactions(NewCharacterOptions.FactionCallback? callback, object? context)
        {
            foreach ((uint id, NewCharacterOptions.Faction faction) in _factions)
            {
                if (!callback(id, faction, context))
                {
                    break;
                }
            }
        }

        public void Clear()
        {
            _factions.Clear();
            _packages.Clear();
            _pilots.Clear();
            _bases.Clear();
        }

        public void AddFaction(NewCharacterOptions.Faction faction)
        {
            _factions.TryAdd(faction.Id, faction);
        }

        public void AddPackage(NewCharacterOptions.Package package)
        {
            _packages.TryAdd(package.Id, package);
        }

        public void AddPilot(NewCharacterOptions.Pilot pilot)
        {
            _pilots.TryAdd(pilot.Id, pilot);
        }

        public void AddBase(NewCharacterOptions.Base @base)
        {
            _bases.TryAdd(@base.Id, @base);
        }

        public void Load(string? file)
        {
            IniFileReader ini = new IniFileReader();
            if (!ini.Open(file))
            {
                GameLog.Error($"failed to open configuration file ({file})");
                return;
            }

            while (ini.ReadHeader())
            {
                if (ini.IsHeader("Faction"))
                {
                    NewCharacterOptions.Faction faction = new NewCharacterOptions.Faction();
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("nickname"))
                        {
                            faction.Id = NicknameId.Create(ini.GetValueString());
                        }
                        else if (ini.IsValue("rep_group"))
                        {
                            faction.ReputationGroup = ini.GetValueString();
                        }
                        else if (ini.IsValue("base"))
                        {
                            NewCharacterOptions.Base @base = new NewCharacterOptions.Base();
                            @base.Id = NicknameId.Create(ini.GetValueString());
                            @base.Nickname = ini.GetValueString();
                            AddBase(@base);
                            faction.Bases.Add(@base.Id);
                        }
                        else if (ini.IsValue("package"))
                        {
                            faction.Packages.Add(NicknameId.Create(ini.GetValueString()));
                        }
                        else if (ini.IsValue("pilot"))
                        {
                            faction.Pilots.Add(NicknameId.Create(ini.GetValueString()));
                        }
                    }
                    AddFaction(faction);
                }
                else if (ini.IsHeader("Package"))
                {
                    NewCharacterOptions.Package package = new NewCharacterOptions.Package();
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("nickname"))
                        {
                            package.Id = NicknameId.Create(ini.GetValueString());
                        }
                        else if (ini.IsValue("strid_name"))
                        {
                        }
                        else if (ini.IsValue("strid_desc"))
                        {
                            package.DescriptionStringId = DoubleToInt(ini.GetValueNumber(0));
                        }
                        else if (ini.IsValue("ship"))
                        {
                            package.Ship = ini.GetValueString();
                        }
                        else if (ini.IsValue("loadout"))
                        {
                            package.Loadout = ini.GetValueString();
                        }
                        else if (ini.IsValue("money"))
                        {
                            package.Money = DoubleToInt(ini.GetValueNumber(0));
                        }
                    }
                    AddPackage(package);
                }
                else if (ini.IsHeader("Pilot"))
                {
                    NewCharacterOptions.Pilot pilot = new NewCharacterOptions.Pilot();
                    while (ini.ReadValue())
                    {
                        if (ini.IsValue("nickname"))
                        {
                            pilot.Id = NicknameId.Create(ini.GetValueString());
                        }
                        else if (ini.IsValue("body"))
                        {
                            pilot.BaseCostume = ini.GetValueString();
                        }
                        else if (ini.IsValue("body.anim"))
                        {
                            ReadList(ini, pilot.BodyAnims);
                        }
                        else if (ini.IsValue("comm"))
                        {
                            pilot.CommCostume = ini.GetValueString();
                        }
                        else if (ini.IsValue("comm.anim"))
                        {
                            ReadList(ini, pilot.CommAnims);
                        }
                        else if (ini.IsValue("voice"))
                        {
                            pilot.Voice = ini.GetValueString();
                        }
                    }
                    AddPilot(pilot);
                }
            }
        }
    }
}
