
namespace Liberty.Game.Common;

public static partial class NewChar
{
    public partial class Faction
    {
        public uint id;
        public string nickname = "";
        public StdSet<uint> bases = new();
        public StdSet<uint> packages = new();
        public StdSet<uint> pilots = new();
    }

    public partial class Package
    {
        public uint id;
        public int stridName;
        public int stridDesc;
        public string ship = "";
        public string loadout = "";
        public int money;
    }

    public partial class Pilot
    {
        public uint id;
        public string baseCostume = "";
        public StdVector<string> bodyAnims = new();
        public string commCostume = "";
        public StdVector<string> commAnims = new();
        public string voice = "";
        public string thumb = "";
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

        public abstract bool add_faction(NewChar.Faction faction);

        public abstract bool add_package(NewChar.Package package);

        public abstract bool add_pilot(NewChar.Pilot pilot);

        public abstract bool add_base(NewChar.Base @base);

        public abstract bool remove_faction(uint id);

        public abstract bool remove_package(uint id);

        public abstract bool remove_pilot(uint id);

        public abstract bool remove_base(uint id);

        public abstract bool load(string? file);

        public abstract bool save(string? file);
    }
    public static NewChar.IDatabase? TheDB = NewCharDB_cpp.TheDatabase;
}
