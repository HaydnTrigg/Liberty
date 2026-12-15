using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public interface ID3DLightControl : IThornComponent
{
    void SetOn(bool isOn);

    void SetLight(D3DLight light);

    void SetDirection(Vector direction);

    void GetOn(ref bool isOn);

    void GetLight(ref D3DLight light);

    void GetDirection(ref Vector direction);
}
