using System.Collections.Generic;

namespace Liberty.Game.Common;

public static partial class NewChar
{
    public partial class Faction
    {
        public uint id;
        public string nickname = "";
        public SortedSet<uint> bases = [];
        public SortedSet<uint> packages = [];
        public SortedSet<uint> pilots = [];
    }

    public partial class Package
    {
        public uint id;
        public int stridDesc;
        public string ship = "";
        public string loadout = "";
        public int money;
    }

    public partial class Pilot
    {
        public uint id;
        public string baseCostume = "";
        public List<string> bodyAnims = [];
        public string commCostume = "";
        public List<string> commAnims = [];
        public string voice = "";
    }

    public partial class Base
    {
        public uint id;
        public string nickname = "";
    }

    public delegate bool FactionCB(uint id, NewChar.Faction? faction, object? context);

    public abstract partial class IDatabase
    {
        public abstract NewChar.Faction? find_faction(uint id);

        public abstract NewChar.Package? find_package(uint id);

        public abstract NewChar.Pilot? find_pilot(uint id);

        public abstract NewChar.Base? find_base(uint id);

        public abstract void enumerate_factions(NewChar.FactionCB? callback, object? context);

        public abstract void clear();

        public abstract void add_faction(NewChar.Faction faction);

        public abstract void add_package(NewChar.Package package);

        public abstract void add_pilot(NewChar.Pilot pilot);

        public abstract void add_base(NewChar.Base @base);

        public abstract void load(string? file);
    }
    public static NewChar.IDatabase? TheDB = NewCharDB_cpp.TheDatabase;
}
