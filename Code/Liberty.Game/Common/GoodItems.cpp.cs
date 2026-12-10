
namespace Liberty.Game.Common;

public static partial class Globals
{
    public static bool arch_is_combinable(uint arch_id)
    {
        GoodInfo? good = GoodList.find_by_archetype(arch_id);
        return good != null && good.multiCount;
    }
}

