global using static Liberty.Game.Common.FORMATION_RTYPE;

namespace Liberty.Game.Common;

public enum FORMATION_RTYPE
{
}

public static partial class IObjAffect
{
    public partial interface RequestCB
    {
        bool response(uint type, uint response, uint param);
    }
}
