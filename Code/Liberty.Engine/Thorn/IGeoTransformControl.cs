using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public interface IGeoTransformControl : IThornComponent
{
    void SetPosition(Vector position);

    void SetOrientation(Matrix3 orientation);

    void GetPosition(ref Vector position);

    void GetOrientation(ref Matrix3 orientation);
}
