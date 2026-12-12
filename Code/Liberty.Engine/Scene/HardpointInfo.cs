using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene;

public struct HardpointInfo
{
    public JointType Type;

    public Vector Point;

    public Matrix3 Orientation;

    public Vector Axis;

    public float Min;

    public float Max;
}
