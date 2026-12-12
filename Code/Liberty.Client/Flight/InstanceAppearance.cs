namespace Liberty.Client.Flight;

public static class InstanceAppearance
{
    public static void Restore(int instance)
    {
        global::Liberty.Rendering.Materials.Appearance.AppearanceRenderer? appearance = RenderHost.Appearance;
        if (appearance != null)
        {
            appearance.Restore(instance);
        }
    }
}
