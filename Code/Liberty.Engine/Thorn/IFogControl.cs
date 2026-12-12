namespace Liberty.Engine.Thorn;

public interface IFogControl
{
    void SetFogOn(bool isOn);

    void SetFogColor(LightRgb color);

    void SetFogRange(float start, float end, float density);

    void SetFogMode(bool table, uint mode);

    void GetFogProperties(ref ThornFogProperties properties);
}
