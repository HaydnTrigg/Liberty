
namespace Liberty.Client.Ximage;
using static Liberty.Client.Ximage.Globals;
using static Liberty.Client.Ximage.DllMain_cpp;

public static partial class Globals
{
    public static void Liberty()
    {
    }

    public static bool DllMain(object? hinstDLL, uint fdwReason, object? lpvReserved)
    {
        return true;
    }
}

internal static partial class DllMain_cpp
{
}
