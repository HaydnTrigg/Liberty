using Liberty.Engine.Scene;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Materials.Appearance;

namespace Liberty.Client.Flight;

public static class EngineAppearance
{
    public static void SetValue(EngineInstance? instance, AppearanceValue value) => RenderHost.Appearance?.SetValue(instance, value);

    public static bool GetMaterial(AppearanceMaterial type, ref MaterialBase? material)
    {
        if (RenderHost.Appearance is { } appearance)
        {
            return (material = appearance.GetMaterial(type)) != null;
        }
        return false;
    }
}
