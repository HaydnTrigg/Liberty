using System;
using Liberty.Engine.Scene;

namespace Liberty.Rendering.Materials.Freelancer;

internal static class RootValue
{
    public static bool TryGetFloat(MaterialServices services, EngineInstance? instance, out float value)
    {
        value = 0;
        if (services.Instances?.TryGetRootValue(instance, out Appearance.AppearanceValue root) != true)
        {
            return false;
        }
        value = BitConverter.UInt32BitsToSingle((uint)root.Bits);
        return true;
    }
}
