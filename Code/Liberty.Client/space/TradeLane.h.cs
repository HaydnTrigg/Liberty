
namespace Liberty.Client;

public partial class TradelaneEvent : global::Liberty.Game.Common.TradelaneEvent
{
    public uint ring1 { get => target; set => target = value; }
    public uint ring2 { get => (uint)nextRing; set => nextRing = (int)value; }
}

public static partial class Globals
{
    public const int BEHAVIOR_EVENT_TRADELANE = 4;
}
