
namespace Liberty.Client;

public static partial class Globals
{
    public static void Appearance_Restore(int instance)
    {
        global::Liberty.Rendering.Materials.Appearance.FLAppearance? appearance = ClientDALib.Appearance;
        if (appearance != null)
        {
            appearance.Restore(instance);
        }
    }
}
