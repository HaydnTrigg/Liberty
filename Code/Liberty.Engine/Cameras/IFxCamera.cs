using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Cameras;

public interface IFxCamera
{
    Vector Position { get; }

    Matrix3 Orientation { get; }

    Transform InverseTransform { get; }
}
