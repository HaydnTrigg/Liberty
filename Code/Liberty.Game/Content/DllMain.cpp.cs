
namespace Liberty.Game.Content;

public static partial class Globals
{
    public static void DllMain()
    {
        Modules.Register("Content.dll", new ModuleExports()
            .Export("CreateInstance", (global::System.Func<uint, string?, Pub.Controller.CreateParms?, IDLL?>)CreateInstance)
            .Export("DestroyInstance", (global::System.Action<IDLL?>)DestroyInstance)
            .Export(CONTENT_CENSUS_EXPORT, (ContentCensusProc)ContentCensus));
    }
}
