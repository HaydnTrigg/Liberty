using Liberty.Platform;

namespace Liberty.Engine.Thorn;

public struct ThornFogProperties
{
    public bool FogOn;

    public bool FogTable;

    public LightRgb FogColor;

    public FogMode FogMode;

    public float FogStart;

    public float FogEnd;

    public float FogDensity;
}
