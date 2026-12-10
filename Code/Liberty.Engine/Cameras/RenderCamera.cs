using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Cameras;

public interface IFxCamera
{
    Vector Position { get; }

    Matrix3 Orientation { get; }

    Transform InverseTransform { get; }
}

public enum Visibility
{
    Undetermined,

    NotVisible,

    SubPixel,

    PartiallyVisible,

    FullyVisible,
}

public record struct ViewPane(int X0, int Y0, int X1, int Y1);

public interface IRenderCamera : IFxCamera
{
    ViewPane Pane { get; }

    float FovX { get; }

    float FovY { get; }

    float ZNear { get; }

    float ZFar { get; }

    float Aspect { get; }

    float Hpc { get; }

    float Vpc { get; }

    Visibility ObjectVisibility(in Vector viewPosition, float radius);

    bool PointToScreen(ref float screenX, ref float screenY, ref float depth, in Vector worldVector);

    float ScreenToPoint(ref Vector worldVector, float screenX, float screenY);
}
