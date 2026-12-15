using Liberty.Files;

namespace Liberty.Engine.Thorn;

public interface IFogControl : IThornComponent
{
    void SetFogOn(bool isOn);

    void SetFogColor(LightRgb color);

    void SetFogRange(float start, float end, float density);

    void SetFogMode(bool table, FogMode mode);

    void GetFogProperties(ref ThornFogProperties properties);
}
