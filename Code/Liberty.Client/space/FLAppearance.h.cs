
namespace Liberty.Client;

public static partial class Globals
{
    public static bool Appearance_Restore(int instance)
    {
        global::Liberty.Rendering.Materials.Appearance.FLAppearance? appearance = ClientDALib.Appearance;
        if (appearance != null)
        {
            return appearance.Restore(instance);
        }
        return false;
    }
}
