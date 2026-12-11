
namespace Liberty.Game.Server;

public static partial class Phantom
{
    public partial class Listener : PhySys.CObjectCB
    {
        public global::System.Collections.Generic.List<uint> entered = new();
        public global::System.Collections.Generic.List<uint> left = new();
        public ObjectType types;
        public object? phantom;
        public uint system;
    }
}

public sealed partial class ServerModule
{
    internal readonly global::System.Collections.Generic.List<Phantom.Listener> phantoms = new();
    internal bool phantomsUpdating;
}
