using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public interface IIKControl : IThornComponent
{
    bool StartIK(ThornIKEvent ikEvent, Vector position, Matrix3 orientation);

    void StopIK(ThornIKEvent ikEvent);

    void UpdateIK(ThornIKEvent ikEvent, Vector position, Matrix3 orientation);
}
