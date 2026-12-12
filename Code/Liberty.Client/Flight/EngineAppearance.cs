namespace Liberty.Client.Flight;

public static class EngineAppearance
{
    public static void SetValue(int instance, global::Liberty.Rendering.Materials.Appearance.AppearanceValue value)
    {
        global::Liberty.Rendering.Materials.Appearance.AppearanceRenderer? appearance = RenderHost.Appearance;
        if (appearance != null)
        {
            appearance.SetValue(instance, value);
        }
    }

    public static bool GetMaterial(int type, ref global::Liberty.Rendering.Materials.IMaterial? material)
    {
        global::Liberty.Rendering.Materials.Appearance.AppearanceRenderer? appearance = RenderHost.Appearance;
        if (appearance != null)
        {
            return (material = appearance.GetMaterial((global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial)type)) != null;
        }
        return false;
    }
}
