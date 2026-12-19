using Liberty.Engine.Scene;
using Liberty.Rendering.Materials.Appearance;

namespace Liberty.Client.Flight;

public static class InstanceAppearance
{
    public static void Restore(EngineInstance? instance) => RenderHost.Appearance?.Restore(instance);
}
