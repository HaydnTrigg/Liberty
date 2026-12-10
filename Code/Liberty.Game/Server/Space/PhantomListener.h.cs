
namespace Liberty.Game.Server;

public static partial class Phantom
{
    public partial class Listener : PhySys.CObjectCB
    {
        public StdList<uint> entered = new();
        public StdList<uint> left = new();
        public uint types;
        public object? phantom;
        public uint system;
    }
}

public static partial class Globals
{
    public static StdList<Phantom.Listener?> phantoms = new();
    public static bool phantomsUpdating;
}
