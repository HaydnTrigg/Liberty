using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Cameras;

public interface IRenderCamera : IFxCamera
{
    ViewPane Pane { get; }

    float FovX { get; }

    float FovY { get; }

    float ZNear { get; }

    float ZFar { get; }

    float Aspect { get; }

    float HorizontalProjectionConstant { get; }

    float VerticalProjectionConstant { get; }

    Visibility ObjectVisibility(in Vector viewPosition, float radius);

    bool PointToScreen(ref float screenX, ref float screenY, ref float depth, in Vector worldVector);

    float ScreenToPoint(ref Vector worldVector, float screenX, float screenY);
}
