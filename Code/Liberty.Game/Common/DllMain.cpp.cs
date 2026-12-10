using static Liberty.Game.Common.DllMain_cpp;

namespace Liberty.Game.Common;

public static partial class Globals
{
    public static void Liberty()
    {
    }

    public static bool DllMain(nint hinstDLL, uint fdwReason, object? lpvReserved)
    {
        switch (fdwReason)
        {
            case 1:
                break;
        }

        return true;
    }
}

internal static partial class DllMain_cpp
{
}
