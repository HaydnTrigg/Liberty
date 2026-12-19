using Liberty.Engine.Mathematics;

namespace Liberty.Thorn;

public interface IMotionPath
{
    bool GetPosition(float progress, ref Vector position);

    bool GetOrientation(float progress, ref Quaternion orientation);

    bool GetTangent(float progress, ref Vector tangent);
}
