using System;
using System.Collections.Generic;
using Liberty.Rendering.Materials.FL;
using Liberty.Rendering.Materials.Shading;

namespace Liberty.Rendering.Materials;

public static class MaterialTypes
{
    private static readonly Dictionary<string, Func<IMaterial>> Types = new(StringComparer.Ordinal)
    {
        ["BatchedMaterial"] = () => new BatchedMaterial(),

        ["SinglePassMaterial"] = () => new SinglePassMaterial(),
        ["DcDtEcOcOt"] = () => new SinglePassMaterial(),
        ["DcDtEcOcOtTwo"] = () => new SinglePassTwoMaterial(),
        ["DcDtEc"] = () => new SinglePassMaterial(),
        ["DcDtEcTwo"] = () => new SinglePassTwoMaterial(),
        ["DcDtEt"] = () => new DcDtEtMaterial(),
        ["DcDt"] = () => new SinglePassMaterial(),
        ["DcDtTwo"] = () => new SinglePassTwoMaterial(),
        ["DcDtOcOt"] = () => new SinglePassMaterial(),
        ["DcDtOcOtTwo"] = () => new SinglePassTwoMaterial(),
        ["EcEt"] = () => new EcEtMaterial(),
        ["EcEtTwo"] = () => new EcEtTwoMaterial(),
        ["AtmosphereMaterial"] = () => new AtmosphereMaterial(),
        ["Nebula"] = () => new NebulaMaterial(),
        ["NebulaTwo"] = () => new NebulaTwoMaterial(),
        ["NullMaterial"] = () => new NullMaterial(),
        ["LightMap"] = () => new LightMapMaterial(),
        ["DetailMapMaterial"] = () => new DetailMapMaterial(),
        ["DetailMap2Dm1Msk2PassMaterial"] = () => new DetailMap2Dm1Msk2PassMaterial(),
        ["Masked2DetailMapMaterial"] = () => new Masked2DetailMapMaterial(),
        ["IllumDetailMapMaterial"] = () => new IllumDetailMapMaterial(),
        ["BtDetailMapMaterial"] = () => new BtDetailMapMaterial(),
        ["BtDetailMapTwoMaterial"] = () => new BtDetailMapTwoMaterial(),

        ["NomadMaterial"] = () => new NomadMaterial(),
        ["NomadMaterialNoBendy"] = () => new NomadMaterial(),
        ["HUDIconMaterial"] = () => new HUDIconMaterial(),
        ["HUDAnimMaterial"] = () => new HUDAnimMaterial(),
        ["ColorizeMaterial"] = () => new ColorizeMaterial(),
        ["CloakMaterial"] = () => new CloakMaterial(),
        ["WireMaterial"] = () => new WireMaterial(),
        ["WireMaterial2"] = () => new WireMaterial2(),
        ["ExclusionZoneMaterial"] = () => new ExclusionZoneMaterial(),
        ["GlassMaterial"] = () => new GlassMaterial(),
        ["HighGlassMaterial"] = () => new GlassMaterial(),
        ["GFGlassMaterial"] = () => new GlassMaterial(),
        ["EnvMapMaterial"] = () => new EnvMapMaterial(),
        ["BackdropMaterial"] = () => new BackdropMaterial(true),
        ["StarsphereMaterial"] = () => new BackdropMaterial(false),
        ["ShadowMaterial"] = () => new ShadowMaterial(),
        ["EngineGlowMaterial"] = () => new EngineGlowMaterial(),
        ["VisibleCounterMaterial"] = () => new VisibleCounterMaterial(),
        ["PlanetWaterMaterial"] = () => new PlanetWaterMaterial(),

        [EyeMaterial.Type] = () => new EyeMaterial(),
    };

    public static IMaterial? Create(string typeName) => Types.TryGetValue(typeName, out Func<IMaterial>? create) ? create() : null;
}
