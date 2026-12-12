using System;
using System.Collections.Generic;

namespace Liberty.Rendering.Alchemy;

internal static class FxNodeClasses
{
    private static readonly Dictionary<string, Func<FxNode?>> s_factories = new(StringComparer.Ordinal)
    {
        ["FxNodeLibrary"] = () => null,
        ["FxAnimatedTransform"] = () => null,
        ["FxAnimatedSingle"] = () => null,
        ["FxRampSingle"] = () => null,
        ["FxRampColor"] = () => null,
        ["FxAnimatedSingleRamp"] = () => null,
        ["FxRampSingleRamp"] = () => null,
        ["FxRampColorRamp"] = () => null,
        ["FxEffectArchetype"] = () => null,
        ["FxEffect"] = () => null,
        ["FxEffectLibrary"] = () => null,
        ["FxNodePropertySet"] = () => null,
        ["FxNode"] = () => new FxNode(),
        ["FxSphereEmitter"] = () => new FxSphereEmitter(),
        ["FxConeEmitter"] = () => new FxConeEmitter(),
        ["FxCubeEmitter"] = () => new FxCubeEmitter(),
        ["FxAirField"] = () => new FxAirField(),
        ["FxGravityField"] = () => new FxGravityField(),
        ["FxCollideField"] = () => new FxCollideField(),
        ["FxColideField"] = () => new FxCollideField(),
        ["FxRadialField"] = () => new FxRadialField(),
        ["FxTurbulenceField"] = () => new FxTurbulenceField(),
        ["FLDustField"] = () => new FLDustField(),
        ["FLBeamField"] = () => new FLBeamField(),
        ["FxBasicAppearance"] = () => new FxBasicAppearance(),
        ["FxParticleAppearance"] = () => new FxParticleAppearance(),
        ["FxRectAppearance"] = () => new FxRectAppearance(),
        ["FxPerpAppearance"] = () => new FxPerpAppearance(),
        ["FxMeshAppearance"] = () => new FxMeshAppearance(),
        ["FxOrientedAppearance"] = () => new FxOrientedAppearance(),
        ["FLDustAppearance"] = () => new FLDustAppearance(),
        ["FLBeamAppearance"] = () => new FLBeamAppearance(),
    };

    public static bool TryCreate(string className, out FxNode? node)
    {
        node = null;
        if (!s_factories.TryGetValue(className, out Func<FxNode?>? factory))
        {
            return false;
        }
        node = factory();
        return true;
    }
}
