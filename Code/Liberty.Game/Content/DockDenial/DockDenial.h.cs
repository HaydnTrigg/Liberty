
namespace Liberty.Game.Content;

public static partial class Globals
{
    public const DOCK_HOST_RESPONSE DOCK_HOSTILE = (DOCK_HOST_RESPONSE)0;

    public static VectorSet<uint> GetClassSet(NpcDirectives? ship)
    {
        VectorSet<uint> classes = new();
        classes.assign(ship!.members.data());
        return classes;
    }
}
