
namespace Liberty.Game.Content;
using static Liberty.Game.Content.DllMain_cpp;

public static partial class Globals
{
    public static void Liberty()
    {
    }

    public static bool DllMain(object? hinstDLL, uint fdwReason, object? lpvReserved)
    {
        switch (fdwReason)
        {
            case 1:
                g_content_module = hinstDLL;
                Modules.Register("Content.dll", new ModuleExports()
                    .Export("CreateInstance", (global::System.Func<uint, string?, Pub.Controller.CreateParms?, IDLL?>)CreateInstance)
                    .Export("DestroyInstance", (global::System.Action<IDLL?>)DestroyInstance)
                    .Export(CONTENT_CENSUS_EXPORT, (ContentCensusProc)ContentCensus));
                break;

            case 0:
                g_content_module = null;
                break;
        }

        return true;
    }
}

internal static partial class DllMain_cpp
{
}
